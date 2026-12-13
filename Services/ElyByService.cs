using System.Text.Json;
using System.Text.Json.Serialization;

namespace MegaSkins.Services;

/// <summary>
/// Fetches textures from Ely.by's skin system.
/// Ely.by answers 204 No Content for usernames it doesn't know, so a 2xx alone is not a hit.
/// </summary>
public class ElyByService : ISkinSource
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ElyByService> _logger;
    private const string BaseUrl = "http://skinsystem.ely.by/textures/";

    public string Name => "Ely.by";

    public int Id => 2;

    public ElyByService(IHttpClientFactory httpClientFactory, ILogger<ElyByService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<SkinContext?> GetSkinContextAsync(string username, CancellationToken cancellationToken = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClients.ElyBy);

        var response = await client.GetAsync($"{BaseUrl}{Uri.EscapeDataString(username)}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogDebug("Ely.by returned {Status} for {Username}", (int)response.StatusCode, username);
            return null;
        }

        // 204 No Content == "unknown username". Deserializing that throws, so bail early.
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            _logger.LogDebug("Ely.by has no textures for {Username}", username);
            return null;
        }

        var data = JsonSerializer.Deserialize<ElyByResponse>(json);
        var skinUrl = data?.Skin?.Url;
        if (string.IsNullOrWhiteSpace(skinUrl))
            return null;

        var isSlim = data!.Skin!.Metadata?.Model == "slim";

        var textures = _httpClientFactory.CreateClient(HttpClients.Textures);
        var skinResponse = await textures.GetAsync(skinUrl, cancellationToken);
        if (!skinResponse.IsSuccessStatusCode)
        {
            _logger.LogWarning("Ely.by texture download failed ({Status}) for {Username}: {Url}",
                (int)skinResponse.StatusCode, username, skinUrl);
            return null;
        }

        var skinBytes = await skinResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        return new SkinContext(skinBytes, isSlim);
    }
}

public class ElyByResponse
{
    [JsonPropertyName("SKIN")]
    public ElyBySkin? Skin { get; set; }
}

public class ElyBySkin
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("metadata")]
    public ElyByMetadata? Metadata { get; set; }
}

public class ElyByMetadata
{
    [JsonPropertyName("model")]
    public string? Model { get; set; }
}
