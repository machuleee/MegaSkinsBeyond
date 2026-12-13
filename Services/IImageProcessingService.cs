using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MegaSkins.Services;

public interface IImageProcessingService
{
    Image<Rgba32> GetAvatar(Image<Rgba32> skin, int size);
    Image<Rgba32> GetSkinFront(Image<Rgba32> skin, int size, bool isSlim);
    Image<Rgba32> GetSkinBack(Image<Rgba32> skin, int size, bool isSlim);
    Image<Rgba32> Get3DAvatar(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null);
    Image<Rgba32> GetIsometricHead(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null);
    Image<Rgba32> GetIsometricBust(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null);
    Image<Rgba32> GetIsometricBody(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null);
    /// <summary>
    /// Scales <paramref name="src"/> to <paramref name="scale"/> times the canvas size and places it centred on a
    /// transparent canvas, shifted by (<paramref name="dx"/>, <paramref name="dy"/>) pixels. Parts that fall outside are cropped.
    /// </summary>
    Image<Rgba32> Reframe(Image<Rgba32> src, int canvasW, int canvasH, float scale, int dx, int dy, bool smooth);
    Image<Rgba32> GetPfp(Image<Rgba32> skin, int size);
    Image<Rgba32> GetBust(Image<Rgba32> skin, int size, bool isSlim);
}
