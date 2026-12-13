
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MegaSkins.Services;

namespace MegaSkins.Services;

public class SkmedixService : ISkinSource
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SkmedixService> _logger;

    private const string ProfileUrl =
    "https://sessionserver.skmedix.pl/profile/secure/";

    public string Name => "SKMedix";

    public int Id => 4;

    public SkmedixService(
        IHttpClientFactory httpClientFactory,
        ILogger<SkmedixService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<SkinContext?> GetSkinContextAsync(
        string username,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Same UUID algorithm as Java UUID.nameUUIDFromBytes().
            var uuidBytes = MD5.HashData(
                Encoding.UTF8.GetBytes("OfflinePlayer:" + username));

            uuidBytes[6] = (byte)((uuidBytes[6] & 0x0F) | 0x30);
            uuidBytes[8] = (byte)((uuidBytes[8] & 0x3F) | 0x80);

            var uuid = new Guid(
                uuidBytes, bigEndian: true).ToString("N");

                // Fetch SKMedix profile.
                var client = _httpClientFactory.CreateClient(
                    HttpClients.Skmedix);

                var profileResponse = await client.GetAsync(
                    $"{ProfileUrl}{uuid}.json",
                    cancellationToken);

                if (!profileResponse.IsSuccessStatusCode)
                    return null;

            var json = await profileResponse.Content
            .ReadAsStringAsync(cancellationToken);

            var profile = JsonSerializer.Deserialize<MojangSessionProfile>(
                json);

            // Reference implementation uses properties[0].value.
            var encodedValue = profile?.Properties?
            .FirstOrDefault()?.Value;

            if (string.IsNullOrWhiteSpace(encodedValue))
                return null;

            // Decode Base64.
            var decodedJson = Encoding.UTF8.GetString(
                Convert.FromBase64String(encodedValue));

            var texturePayload =
            JsonSerializer.Deserialize<MojangTexturePayload>(
                decodedJson);

            var skin = texturePayload?.Textures?.Skin;

            if (string.IsNullOrWhiteSpace(skin?.Url))
                return null;

            if (!Uri.TryCreate(
                skin.Url,
                UriKind.Absolute,
                out var skinUri))
                return null;

            // Only accept SKMedix texture URLs.
            if (skinUri.Host != "textures.skmedix.pl")
                return null;

            _logger.LogInformation(
                "Resolved SKMedix skin for {Username}: {Url}",
                username,
                skin.Url);

            // Download the actual texture.
            var textureClient = _httpClientFactory.CreateClient(
                HttpClients.Textures);

            var skinResponse = await textureClient.GetAsync(
                skinUri,
                cancellationToken);

            if (!skinResponse.IsSuccessStatusCode)
                return null;

            var skinBytes = await skinResponse.Content
            .ReadAsByteArrayAsync(cancellationToken);

            var isSlim = skin.Metadata?.Model == "slim";

            return new SkinContext(skinBytes, isSlim);
        }
        catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "SKMedix lookup failed for {Username}",
                username);

            return null;
        }
    }
}
