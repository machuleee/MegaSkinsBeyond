using Microsoft.Extensions.Caching.Memory;

namespace MegaSkins.Services;

/// <summary>Named <see cref="IHttpClientFactory"/> clients, so each upstream gets its own timeout and headers.</summary>
public static class HttpClients
{
    public const string Mojang = "mojang";
    public const string ElyBy = "elyby";
    public const string TLauncher = "tlauncher";
    public const string Skmedix = "skmedix";
    public const string Textures = "textures";
}

/// <summary>
/// Tries every registered <see cref="ISkinSource"/> in order and caches the winner.
/// Sources are consulted in DI registration order, so Program.cs decides the priority.
/// </summary>
public class SkinService : ISkinService
{
    private readonly IReadOnlyList<ISkinSource> _sources;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<SkinService> _logger;

    private static readonly TimeSpan HitTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MissTtl = TimeSpan.FromMinutes(2);
    /// <summary>Short on purpose: an outage or rate limit should be retried soon, but not by every request.</summary>
    private static readonly TimeSpan UnavailableTtl = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(25);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<Task<SkinLookup>>> _inFlight = new();

    /// <summary>Minecraft's default Steve skin, bundled with the app (Assets/steve.png), so the fallback never depends on the network.</summary>
    private static readonly Lazy<byte[]?> SteveSkin = new(() =>
    {
        using var stream = typeof(SkinService).Assembly.GetManifestResourceStream("steve.png");
        if (stream == null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    });

    public SkinService(
        IEnumerable<ISkinSource> sources,
        IHttpClientFactory httpClientFactory,
        IMemoryCache cache,
        ILogger<SkinService> logger)
    {
        _sources = sources.ToList();
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Validates a <c>?priority=</c> value: distinct digits, each the Id of a registered source.
    /// Null or empty is valid and means the default order.
    /// </summary>
    public bool TryParsePriority(string? priority) => TryOrder(priority, out _);

    private bool TryOrder(string? priority, out List<ISkinSource> ordered)
    {
        ordered = new List<ISkinSource>(_sources);
        if (string.IsNullOrEmpty(priority))
            return true;

        var chosen = new List<ISkinSource>();
        foreach (var ch in priority)
        {
            var source = _sources.FirstOrDefault(s => ch >= '0' && ch <= '9' && s.Id == ch - '0');
            if (source == null || chosen.Contains(source))
                return false;
            chosen.Add(source);
        }

        // Anything not listed stays as a fallback, in its default order.
        ordered = chosen.Concat(_sources.Where(s => !chosen.Contains(s))).ToList();
        return true;
    }

    public async Task<SkinContext?> GetSkinContextAsync(string username, string? priority = null, CancellationToken cancellationToken = default)
        => (await LookupAsync(username, priority, cancellationToken)).Context;

    public async Task<SkinLookup> LookupAsync(string username, string? priority = null, CancellationToken cancellationToken = default)
    {
        if (!TryOrder(priority, out var ordered))
            ordered = new List<ISkinSource>(_sources);

        var cacheKey = $"skin:{username.ToLowerInvariant()}:{string.Concat(ordered.Select(s => s.Id))}";

        if (_cache.TryGetValue(cacheKey, out SkinLookup? cached) && cached != null)
            return cached;

        // Concurrent requests for the same player share one upstream lookup instead of each making their own.
        // The shared lookup is not tied to any single caller's cancellation, so one client hanging up
        // doesn't fail the others; each caller still stops waiting when its own request is aborted.
        var shared = _inFlight.GetOrAdd(cacheKey, key => new Lazy<Task<SkinLookup>>(() => RunLookupAsync(key, username, ordered)));
        return await shared.Value.WaitAsync(cancellationToken);
    }

    private async Task<SkinLookup> RunLookupAsync(string cacheKey, string username, List<ISkinSource> ordered)
    {
        try
        {
            using var timeout = new CancellationTokenSource(LookupTimeout);
            var (result, degraded) = await QuerySourcesAsync(username, ordered, timeout.Token);

            // A skin found while a higher-priority source was down may not be the player's real one, so re-check soon.
            var ttl = result.Status switch
            {
                SkinLookupStatus.Found => degraded ? UnavailableTtl : HitTtl,
                SkinLookupStatus.NotFound => MissTtl,
                _ => UnavailableTtl
            };
            _cache.Set(cacheKey, result, ttl);
            return result;
        }
        finally
        {
            _inFlight.TryRemove(cacheKey, out _);
        }
    }

    private async Task<(SkinLookup Result, bool Degraded)> QuerySourcesAsync(string username, List<ISkinSource> ordered, CancellationToken ct)
    {
        var anyUnavailable = false;

        foreach (var source in ordered)
        {
            try
            {
                var context = await source.GetSkinContextAsync(username, ct);
                if (context != null)
                {
                    _logger.LogInformation("Resolved {Username} via {Source}", username, source.Name);
                    return (new SkinLookup(SkinLookupStatus.Found, context), anyUnavailable);
                }
            }
            catch (Exception ex)
            {
                anyUnavailable = true;
                _logger.LogWarning("{Source} could not answer for {Username}: {Reason}", source.Name, username, ex.Message);
            }
        }

        if (anyUnavailable)
            return (SkinLookup.Unavailable, true);

        _logger.LogInformation("No source had a skin for {Username}", username);
        return (SkinLookup.NotFound, false);
    }

    public async Task<byte[]?> GetSkinAsync(string username, string? priority = null, CancellationToken cancellationToken = default)
    {
        var context = await GetSkinContextAsync(username, priority, cancellationToken);
        return context?.SkinBytes;
    }

    public Task<byte[]?> GetDefaultSkinAsync(CancellationToken cancellationToken = default)
    {
        var steve = SteveSkin.Value;
        if (steve == null)
            _logger.LogError("The bundled Steve skin is missing from the assembly");
        return Task.FromResult(steve);
    }
}
