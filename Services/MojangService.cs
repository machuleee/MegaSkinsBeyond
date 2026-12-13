using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;

namespace MegaSkins.Services;

/// <summary>
/// Fetches textures straight from Mojang.
///
/// Two hops are required:
///   1. api.mojang.com        username -> UUID
///   2. sessionserver.mojang  UUID     -> base64 texture payload
///
/// Both are rate limited (sessionserver allows roughly one request per profile per minute),
/// so UUID lookups are cached aggressively and misses are cached too.
/// </summary>
public class MojangService : ISkinSource
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<MojangService> _logger;

    private const string ProfileLookupUrl = "https://api.mojang.com/users/profiles/minecraft/";
    private const string SessionProfileUrl = "https://sessionserver.mojang.com/session/minecraft/profile/";

    private static readonly TimeSpan UuidTtl = TimeSpan.FromHours(12);
    private static readonly TimeSpan UnknownNameTtl = TimeSpan.FromMinutes(30);

    /// <summary>Cached marker for "Mojang does not have this username".</summary>
    private const string NoSuchPlayer = "";

    public string Name => "Mojang";

    public int Id => 1;

    public MojangService(IHttpClientFactory httpClientFactory, IMemoryCache cache, ILogger<MojangService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<SkinContext?> GetSkinContextAsync(string username, CancellationToken cancellationToken = default)
    {
        var uuid = await ResolveUuidAsync(username, cancellationToken);
        if (string.IsNullOrEmpty(uuid))
            return null;

        var texture = await GetSkinTextureAsync(uuid, cancellationToken);
        if (texture is null)
            return null;

        var textures = _httpClientFactory.CreateClient(HttpClients.Textures);
        var skinResponse = await textures.GetAsync(texture.Url, cancellationToken);
        if (!skinResponse.IsSuccessStatusCode)
        {
            _logger.LogWarning("Mojang texture download failed ({Status}) for {Username}: {Url}",
                (int)skinResponse.StatusCode, username, texture.Url);
            return null;
        }

        var skinBytes = await skinResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        var isSlim = texture.Metadata?.Model == "slim";

        return new SkinContext(skinBytes, isSlim);
    }

    /// <summary>Resolves a username to a dashless UUID, or null when Mojang has no such player.</summary>
    private async Task<string?> ResolveUuidAsync(string username, CancellationToken cancellationToken)
    {
        var cacheKey = $"mojang:uuid:{username.ToLowerInvariant()}";
        if (_cache.TryGetValue(cacheKey, out string? cached))
            return cached == NoSuchPlayer ? null : cached;

        var client = _httpClientFactory.CreateClient(HttpClients.Mojang);
        var response = await client.GetAsync($"{ProfileLookupUrl}{Uri.EscapeDataString(username)}", cancellationToken);

        // 404 (and the legacy 204) both mean "no such player".
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent)
        {
            _cache.Set(cacheKey, NoSuchPlayer, UnknownNameTtl);
            return null;
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            _logger.LogWarning("Mojang rate limited the username lookup for {Username}", username);
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Mojang username lookup returned {Status} for {Username}",
                (int)response.StatusCode, username);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            _cache.Set(cacheKey, NoSuchPlayer, UnknownNameTtl);
            return null;
        }

        var profile = JsonSerializer.Deserialize<MojangProfileLookup>(json);
        var uuid = profile?.Id;
        if (string.IsNullOrWhiteSpace(uuid))
        {
            _cache.Set(cacheKey, NoSuchPlayer, UnknownNameTtl);
            return null;
        }

        _cache.Set(cacheKey, uuid, UuidTtl);
        return uuid;
    }

    /// <summary>Pulls the SKIN entry out of the session server's base64 texture property.</summary>
    private async Task<MojangTexture?> GetSkinTextureAsync(string uuid, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(HttpClients.Mojang);
        var response = await client.GetAsync($"{SessionProfileUrl}{uuid}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            _logger.LogWarning("Mojang rate limited the profile lookup for {Uuid}", uuid);
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Mojang profile lookup returned {Status} for {Uuid}", (int)response.StatusCode, uuid);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        var profile = JsonSerializer.Deserialize<MojangSessionProfile>(json);
        var encoded = profile?.Properties?
            .FirstOrDefault(p => string.Equals(p.Name, "textures", StringComparison.OrdinalIgnoreCase))?.Value;

        if (string.IsNullOrWhiteSpace(encoded))
            return null;

        MojangTexturePayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<MojangTexturePayload>(
                Encoding.UTF8.GetString(Convert.FromBase64String(encoded)));
        }
        catch (FormatException ex)
        {
            _logger.LogWarning(ex, "Mojang returned a malformed texture property for {Uuid}", uuid);
            return null;
        }

        // A player who never uploaded a skin has no SKIN entry; let the caller fall through.
        var skin = payload?.Textures?.Skin;
        return string.IsNullOrWhiteSpace(skin?.Url) ? null : skin;
    }
}

public class MojangProfileLookup
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public class MojangSessionProfile
{
    [JsonPropertyName("properties")]
    public List<MojangProperty>? Properties { get; set; }
}

public class MojangProperty
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }
}

public class MojangTexturePayload
{
    [JsonPropertyName("textures")]
    public MojangTextures? Textures { get; set; }
}

public class MojangTextures
{
    [JsonPropertyName("SKIN")]
    public MojangTexture? Skin { get; set; }
}

public class MojangTexture
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("metadata")]
    public MojangTextureMetadata? Metadata { get; set; }
}

public class MojangTextureMetadata
{
    [JsonPropertyName("model")]
    public string? Model { get; set; }
}
