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
    {
        if (!TryOrder(priority, out var ordered))
            ordered = new List<ISkinSource>(_sources);

        var cacheKey = $"skin:{username.ToLowerInvariant()}:{string.Concat(ordered.Select(s => s.Id))}";

        // A cached null is a real answer ("nobody has this skin"), so check for the entry, not the value.
        if (_cache.TryGetValue(cacheKey, out object? cached))
            return cached as SkinContext;

        foreach (var source in ordered)
        {
            try
            {
                var context = await source.GetSkinContextAsync(username, cancellationToken);
                if (context != null)
                {
                    _logger.LogInformation("Resolved {Username} via {Source}", username, source.Name);
                    _cache.Set(cacheKey, context, HitTtl);
                    return context;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "{Source} failed to resolve {Username}", source.Name, username);
            }
        }

        _logger.LogInformation("No source had a skin for {Username}", username);
        _cache.Set<SkinContext?>(cacheKey, null, MissTtl);
        return null;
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
