using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace MegaSkins.Services;

public class ImageProcessingService : IImageProcessingService
{
    public Image<Rgba32> GetAvatar(Image<Rgba32> skin, int size)
    {
        var head = ExtractFace(skin, 8, 8, 40, 8);

        head.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(size, size),
            Sampler = KnownResamplers.NearestNeighbor
        }));

        return head;
    }

    public Image<Rgba32> GetSkinFront(Image<Rgba32> skin, int size, bool isSlim)
    {
        return BuildBody(skin, size, true, isSlim);
    }

    public Image<Rgba32> GetSkinBack(Image<Rgba32> skin, int size, bool isSlim)
    {
        return BuildBody(skin, size, false, isSlim);
    }

    public Image<Rgba32> Get3DAvatar(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null)
        => Tiny3DRenderer.Render(skin, size, isSlim, view, options);

    public Image<Rgba32> GetIsometricHead(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null)
        => Tiny3DRenderer.RenderIsometricHead(skin, size, isSlim, view, options);

    public Image<Rgba32> GetIsometricBust(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null)
        => Tiny3DRenderer.RenderIsometricBust(skin, size, isSlim, view, options);

    public Image<Rgba32> GetIsometricBody(Image<Rgba32> skin, int size, bool isSlim, Tiny3DRenderer.View view = default, Tiny3DRenderer.Options? options = null)
        => Tiny3DRenderer.RenderIsometricBody(skin, size, isSlim, view, options);

    public Image<Rgba32> Reframe(Image<Rgba32> src, int canvasW, int canvasH, float scale, int dx, int dy, bool smooth)
    {
        var tw = Math.Max(1, (int)Math.Round(canvasW * scale));
        var th = Math.Max(1, (int)Math.Round(canvasH * scale));

        using var scaled = src.Clone(ctx =>
        {
            if (src.Width != tw || src.Height != th)
                ctx.Resize(tw, th, smooth ? KnownResamplers.Bicubic : KnownResamplers.NearestNeighbor);
        });

        var canvas = new Image<Rgba32>(canvasW, canvasH);
        var origin = new Point((canvasW - tw) / 2 + dx, (canvasH - th) / 2 + dy);
        canvas.Mutate(ctx => ctx.DrawImage(scaled, origin, 1f));
        return canvas;
    }

    /// <summary>
    /// Stylized 20x20 portrait bust (head and shoulders) composed from several skin regions, lightly shaded toward
    /// the bottom-right, then scaled to size x size. Port of tinybrickboy/mcskin-api internal/render/render.go Pfp (MIT).
    /// </summary>
    public Image<Rgba32> GetPfp(Image<Rgba32> skin, int size)
    {
        const int dim = 20;
        var canvas = new Image<Rgba32>(dim, dim);
        var legacy = skin.Height <= 32;

        void Blit(int sx, int sy, int w, int h, int dx, int dy)
        {
            using var piece = new Image<Rgba32>(w, h);
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (sx + x < skin.Width && sy + y < skin.Height)
                        piece[x, y] = skin[sx + x, sy + y];
            canvas.Mutate(ctx => ctx.DrawImage(piece, new Point(dx, dy), 1f));
        }

        // Base layer
        Blit(8, 9, 7, 7, 8, 4);   // head
        Blit(5, 9, 3, 7, 5, 4);   // head side
        if (legacy) Blit(44, 20, 3, 7, 12, 13); else Blit(36, 52, 3, 7, 12, 13); // right arm side
        Blit(21, 20, 6, 1, 7, 11); // chest neck line
        Blit(20, 21, 8, 8, 6, 12); // chest
        Blit(44, 20, 3, 7, 5, 13); // left arm side

        // Overlay layer. A fully opaque hat region is a legacy artifact that would black out the face.
        if (!HatFullyOpaque(skin))
        {
            Blit(40, 9, 7, 7, 8, 4);
            Blit(33, 9, 3, 7, 5, 4);
        }
        if (!legacy)
        {
            Blit(52, 52, 3, 7, 12, 13);
            Blit(52, 36, 3, 7, 5, 13);
            Blit(20, 37, 8, 8, 6, 12);
            Blit(21, 36, 6, 1, 7, 11);
        }

        // Darken opaque pixels toward the bottom-right for a touch of depth.
        for (var y = 0; y < dim; y++)
        {
            for (var x = 0; x < dim; x++)
            {
                var p = canvas[x, y];
                if (p.A == 0) continue;
                var k = 1 - (x + y) * 60.0 / (2 * (dim - 1)) / 255;
                canvas[x, y] = new Rgba32((byte)(p.R * k), (byte)(p.G * k), (byte)(p.B * k), p.A);
            }
        }

        canvas.Mutate(ctx => ctx.Resize(new ResizeOptions { Size = new Size(size, size), Sampler = KnownResamplers.NearestNeighbor }));
        return canvas;
    }

    private static bool HatFullyOpaque(Image<Rgba32> skin)
    {
        for (var y = 8; y < 16; y++)
            for (var x = 40; x < 48; x++)
                if (x >= skin.Width || y >= skin.Height || skin[x, y].A != 255)
                    return false;
        return true;
    }

    public Image<Rgba32> GetBust(Image<Rgba32> skin, int size, bool isSlim)
    {
        using var fullBody = GetSkinFront(skin, 160, isSlim); // Render at higher res first
        // Crop top half (head + shoulders)
        var bust = fullBody.Clone(ctx => ctx.Crop(new Rectangle(0, 0, fullBody.Width, fullBody.Height / 2)));

        bust.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(size, size),
            Sampler = KnownResamplers.NearestNeighbor
        }));

        return bust;
    }

    private Image<Rgba32> BuildBody(Image<Rgba32> skin, int size, bool front, bool isSlim)
    {
        var is64x64 = skin.Height == 64;
        var canvas = new Image<Rgba32>(16, 32);
        int armWidth = isSlim ? 3 : 4;

        // Head
        var head = ExtractPart(skin, front ? 8 : 24, 8, 8, 8, front ? 40 : 56, 8);
        canvas.Mutate(ctx => ctx.DrawImage(head, new Point(4, 0), 1f));

        // Body
        var body = ExtractPart(skin, front ? 20 : 32, 20, 8, 12, front ? 20 : 32, 36);
        canvas.Mutate(ctx => ctx.DrawImage(body, new Point(4, 8), 1f));

        // Arms
        Image<Rgba32> leftArm, rightArm;

        if (front)
        {
            // Right Arm (User's Left)
            rightArm = ExtractPart(skin, 44, 20, armWidth, 12, 44, 36);

            // Left Arm (User's Right)
            if (is64x64)
                leftArm = ExtractPart(skin, 36, 52, armWidth, 12, 52, 52);
            else
            {
                leftArm = rightArm.Clone(ctx => ctx.Flip(FlipMode.Horizontal));
            }

            canvas.Mutate(ctx => ctx.DrawImage(rightArm, new Point(isSlim ? 1 : 0, 8), 1f));
            canvas.Mutate(ctx => ctx.DrawImage(leftArm, new Point(12, 8), 1f));
        }
        else
        {
            // Back View
            Image<Rgba32> rightArmBack = ExtractPart(skin, isSlim ? 51 : 52, 20, armWidth, 12, isSlim ? 51 : 52, 36);
            Image<Rgba32> leftArmBack;

            if (is64x64)
                leftArmBack = ExtractPart(skin, isSlim ? 43 : 44, 52, armWidth, 12, isSlim ? 59 : 60, 52);
            else
                leftArmBack = rightArmBack.Clone(ctx => ctx.Flip(FlipMode.Horizontal));

            canvas.Mutate(ctx => ctx.DrawImage(leftArmBack, new Point(isSlim ? 1 : 0, 8), 1f));
            canvas.Mutate(ctx => ctx.DrawImage(rightArmBack, new Point(12, 8), 1f));
        }

        // Legs
        Image<Rgba32> leftLeg, rightLeg;

        if (front)
        {
            rightLeg = ExtractPart(skin, 4, 20, 4, 12, 4, 36);

            if (is64x64)
                leftLeg = ExtractPart(skin, 20, 52, 4, 12, 4, 52);
            else
                leftLeg = rightLeg.Clone(ctx => ctx.Flip(FlipMode.Horizontal));

            canvas.Mutate(ctx => ctx.DrawImage(rightLeg, new Point(4, 20), 1f));
            canvas.Mutate(ctx => ctx.DrawImage(leftLeg, new Point(8, 20), 1f));
        }
        else
        {
            Image<Rgba32> rightLegBack = ExtractPart(skin, 12, 20, 4, 12, 12, 36);
            Image<Rgba32> leftLegBack;

            if (is64x64)
                leftLegBack = ExtractPart(skin, 28, 52, 4, 12, 12, 52);
            else
                leftLegBack = rightLegBack.Clone(ctx => ctx.Flip(FlipMode.Horizontal));

            canvas.Mutate(ctx => ctx.DrawImage(leftLegBack, new Point(4, 20), 1f));
            canvas.Mutate(ctx => ctx.DrawImage(rightLegBack, new Point(8, 20), 1f));
        }

        canvas.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(size / 2, size),
            Sampler = KnownResamplers.NearestNeighbor
        }));

        return canvas;
    }

    private Image<Rgba32> ExtractPart(Image<Rgba32> skin, int x, int y, int w, int h, int hatX, int hatY)
    {
        var part = skin.Clone(ctx => ctx.Crop(new Rectangle(x, y, w, h)));

        // Only try to extract hat/layer if it fits in the image
        if (hatX + w <= skin.Width && hatY + h <= skin.Height)
        {
            var layer = skin.Clone(ctx => ctx.Crop(new Rectangle(hatX, hatY, w, h)));
            part.Mutate(ctx => ctx.DrawImage(layer, new Point(0, 0), 1f));
        }

        return part;
    }

    private Image<Rgba32> ExtractFace(Image<Rgba32> skin, int x, int y, int hatX, int hatY)
    {
        return ExtractPart(skin, x, y, 8, 8, hatX, hatY);
    }
}
