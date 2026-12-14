using System.Net;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;

namespace MegaSkins.Services;

/// <summary>
/// Downloads a skin texture with limits, so a hostile or broken upstream can't exhaust memory:
/// a byte cap while streaming, then a header-only check that it is a PNG of a sane size.
/// </summary>
public static class TextureDownloader
{
    public const int MaxBytes = 512 * 1024;
    public const int MaxDimension = 1024;
    public const int MinWidth = 64, MinHeight = 32;

    /// <summary>Returns the PNG bytes, or null when the upstream has no usable texture. Throws <see cref="SkinSourceUnavailableException"/> on 429/5xx.</summary>
    public static async Task<byte[]?> DownloadAsync(HttpClient client, Uri url, string sourceName, ILogger logger, CancellationToken ct)
    {
        if (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
            return null;

        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        ThrowIfUnavailable(response, sourceName);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("{Source} texture download failed ({Status}): {Url}", sourceName, (int)response.StatusCode, url);
            return null;
        }

        if (response.Content.Headers.ContentLength > MaxBytes)
        {
            logger.LogWarning("{Source} texture is too large ({Length} bytes): {Url}", sourceName, response.Content.Headers.ContentLength, url);
            return null;
        }

        var bytes = await ReadCappedAsync(await response.Content.ReadAsStreamAsync(ct), ct);
        if (bytes == null)
        {
            logger.LogWarning("{Source} texture exceeded {Max} bytes: {Url}", sourceName, MaxBytes, url);
            return null;
        }

        return IsValidSkin(bytes) ? bytes : Reject(logger, sourceName, url);
    }

    /// <summary>True for a PNG whose size looks like a skin. Reads only the header.</summary>
    public static bool IsValidSkin(byte[] bytes)
    {
        if (bytes.Length < 8)
            return false;

        try
        {
            var info = Image.Identify(bytes);
            return info != null
                   && info.Metadata.DecodedImageFormat is PngFormat
                   && info.Width >= MinWidth && info.Height >= MinHeight
                   && info.Width <= MaxDimension && info.Height <= MaxDimension;
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Throws when a response means "the source is having trouble", as opposed to "no such player".</summary>
    public static void ThrowIfUnavailable(HttpResponseMessage response, string sourceName)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
            throw new SkinSourceUnavailableException($"{sourceName} answered {(int)response.StatusCode}");
    }

    private static byte[]? Reject(ILogger logger, string sourceName, Uri url)
    {
        logger.LogWarning("{Source} returned something that is not a valid skin PNG: {Url}", sourceName, url);
        return null;
    }

    private static async Task<byte[]?> ReadCappedAsync(Stream stream, CancellationToken ct)
    {
        await using var _ = stream;
        using var ms = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (ms.Length + read > MaxBytes)
                return null;
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }
}
