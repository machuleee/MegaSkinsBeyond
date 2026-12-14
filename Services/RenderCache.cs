using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace MegaSkins.Services;

/// <summary>A rendered PNG plus its ETag.</summary>
public sealed record RenderedImage(byte[] Png, string ETag);

/// <summary>
/// Remembers finished PNG renders so repeat requests skip the skin decode and the render.
/// It has its own size-limited cache (entries are sized in bytes), separate from the skin cache.
/// </summary>
public sealed class RenderCache
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
    private const long MaxBytes = 64L * 1024 * 1024;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = MaxBytes });

    public bool TryGet(string key, out RenderedImage? image) => _cache.TryGetValue(key, out image);

    /// <summary>Wraps a PNG with its ETag without remembering it.</summary>
    public static RenderedImage Create(byte[] png) =>
        new(png, $"\"{Convert.ToHexString(SHA256.HashData(png), 0, 8).ToLowerInvariant()}\"");

    public RenderedImage Add(string key, byte[] png)
    {
        var image = Create(png);
        _cache.Set(key, image, new MemoryCacheEntryOptions
        {
            Size = png.Length,
            AbsoluteExpirationRelativeToNow = Ttl
        });
        return image;
    }
}
