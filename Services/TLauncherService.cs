using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MegaSkins.Services;

/// <summary>
/// Resolves skins from TLauncher's name-based texture profile endpoint.
/// The profile returns a SKIN object containing the image URL and optional model metadata.
/// </summary>
public sealed class TLauncherService : ISkinSource
{
    private const string ProfileUrl = "https://auth.tlauncher.org/skin/profile/texture/login/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TLauncherService> _logger;

    public string Name => "TLauncher";

    public int Id => 3;

    public TLauncherService(IHttpClientFactory httpClientFactory, ILogger<TLauncherService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<SkinContext?> GetSkinContextAsync(
        string username,
        CancellationToken cancellationToken = default)
    {
        var client = _httpClientFactory.CreateClient(HttpClients.TLauncher);
        using var response = await client.GetAsync(
            $"{ProfileUrl}{Uri.EscapeDataString(username)}", cancellationToken);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent)
            return null;

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogDebug("TLauncher returned {Status} for {Username}",
                (int)response.StatusCode, username);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        TLauncherProfile? profile;
        try
        {
            profile = JsonSerializer.Deserialize<TLauncherProfile>(json);
        }
        catch (JsonException ex)
        {
            // Unknown usernames may be answered with a non-JSON error page.
            _logger.LogDebug(ex, "TLauncher returned an unreadable profile for {Username}", username);
            return null;
        }

        var skin = profile?.Skin;
        if (!Uri.TryCreate(skin?.Url, UriKind.Absolute, out var skinUri) ||
            (skinUri.Scheme != Uri.UriSchemeHttps && skinUri.Scheme != Uri.UriSchemeHttp))
            return null;

        var textureClient = _httpClientFactory.CreateClient(HttpClients.Textures);
        using var textureResponse = await textureClient.GetAsync(skinUri, cancellationToken);
        if (!textureResponse.IsSuccessStatusCode)
        {
            _logger.LogWarning("TLauncher texture download failed ({Status}) for {Username}: {Url}",
                (int)textureResponse.StatusCode, username, skinUri);
            return null;
        }

        var bytes = await textureResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length == 0)
            return null;

        return new SkinContext(bytes, skin?.Metadata?.Model == "slim");
    }
}

public sealed class TLauncherProfile
{
    [JsonPropertyName("SKIN")]
    public MojangTexture? Skin { get; set; }
}

