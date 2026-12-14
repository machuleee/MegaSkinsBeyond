using MegaSkins.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace MegaSkins.Tests;

public class TextureDownloaderTests
{
    private static byte[] Png(int w, int h)
    {
        using var img = new Image<Rgba32>(w, h);
        using var ms = new MemoryStream();
        img.SaveAsPng(ms);
        return ms.ToArray();
    }

    [Fact] public void Real_skin_is_valid() => Assert.True(TextureDownloader.IsValidSkin(Skins.Steve()));
    [Fact] public void Legacy_64x32_skin_is_valid() => Assert.True(TextureDownloader.IsValidSkin(Png(64, 32)));
    [Fact] public void Tiny_image_is_rejected() => Assert.False(TextureDownloader.IsValidSkin(Png(8, 8)));
    [Fact] public void Huge_image_is_rejected() => Assert.False(TextureDownloader.IsValidSkin(Png(4096, 4096)));
    [Fact] public void Not_an_image_is_rejected() => Assert.False(TextureDownloader.IsValidSkin("<html>nope</html>"u8.ToArray()));
    [Fact] public void Empty_is_rejected() => Assert.False(TextureDownloader.IsValidSkin(Array.Empty<byte>()));

    [Theory]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public void Rate_limits_and_server_errors_mean_unavailable(int status)
    {
        using var response = new HttpResponseMessage((System.Net.HttpStatusCode)status);
        Assert.Throws<SkinSourceUnavailableException>(() => TextureDownloader.ThrowIfUnavailable(response, "X"));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    [InlineData(404)]
    public void Not_found_is_not_unavailable(int status)
    {
        using var response = new HttpResponseMessage((System.Net.HttpStatusCode)status);
        TextureDownloader.ThrowIfUnavailable(response, "X");
    }
}
