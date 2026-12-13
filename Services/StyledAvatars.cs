using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace MegaSkins.Services;

/// <summary>
/// Flat pixel-art avatar styles built from the front of the skin: Mini (big-head chibi) and Drops
/// (oversized head with a visible side, squashed body). Both honour the second-layer toggles.
/// </summary>
public static class StyledAvatars
{
    /// <summary>Front view of the whole player on a 16x32 canvas, with per-part second layers.</summary>
    public static Image<Rgba32> ComposeFront(Image<Rgba32> skin, bool slim, Tiny3DRenderer.Options opt)
    {
        var canvas = new Image<Rgba32>(16, 32);
        var legacy = skin.Height <= 32;
        var aw = slim ? 3 : 4;

        void Draw(int sx, int sy, int w, int h, int dx, int dy, bool flip = false)
        {
            if (sx + w > skin.Width || sy + h > skin.Height) return;
            using var piece = skin.Clone(c => { c.Crop(new Rectangle(sx, sy, w, h)); if (flip) c.Flip(FlipMode.Horizontal); });
            canvas.Mutate(c => c.DrawImage(piece, new Point(dx, dy), 1f));
        }

        Draw(8, 8, 8, 8, 4, 0);
        if (opt.Hat && !HatFullyOpaque(skin)) Draw(40, 8, 8, 8, 4, 0);

        Draw(20, 20, 8, 12, 4, 8);
        if (!legacy && opt.Jacket) Draw(20, 36, 8, 12, 4, 8);

        // Player's right limbs sit on the left of a front view.
        Draw(44, 20, aw, 12, slim ? 1 : 0, 8);
        if (!legacy && opt.RightSleeve) Draw(44, 36, aw, 12, slim ? 1 : 0, 8);
        if (legacy) Draw(44, 20, aw, 12, 12, 8, flip: true);
        else
        {
            Draw(36, 52, aw, 12, 12, 8);
            if (opt.LeftSleeve) Draw(52, 52, aw, 12, 12, 8);
        }

        Draw(4, 20, 4, 12, 4, 20);
        if (!legacy && opt.RightPants) Draw(4, 36, 4, 12, 4, 20);
        if (legacy) Draw(4, 20, 4, 12, 8, 20, flip: true);
        else
        {
            Draw(20, 52, 4, 12, 8, 20);
            if (opt.LeftPants) Draw(4, 52, 4, 12, 8, 20);
        }
        return canvas;
    }

    /// <summary>Back view of the whole player on a 16x32 canvas, with per-part second layers.</summary>
    public static Image<Rgba32> ComposeBack(Image<Rgba32> skin, bool slim, Tiny3DRenderer.Options opt)
    {
        var canvas = new Image<Rgba32>(16, 32);
        var legacy = skin.Height <= 32;
        var aw = slim ? 3 : 4;

        void Draw(int sx, int sy, int w, int h, int dx, int dy, bool flip = false)
        {
            if (sx + w > skin.Width || sy + h > skin.Height) return;
            using var piece = skin.Clone(c => { c.Crop(new Rectangle(sx, sy, w, h)); if (flip) c.Flip(FlipMode.Horizontal); });
            canvas.Mutate(c => c.DrawImage(piece, new Point(dx, dy), 1f));
        }

        Draw(24, 8, 8, 8, 4, 0);
        if (opt.Hat) Draw(56, 8, 8, 8, 4, 0);

        Draw(32, 20, 8, 12, 4, 8);
        if (!legacy && opt.Jacket) Draw(32, 36, 8, 12, 4, 8);

        // Back view: the player's left limbs sit on the left of the canvas.
        var rightArmX = 40 + 8 + aw;
        if (legacy) Draw(rightArmX, 20, aw, 12, slim ? 1 : 0, 8, flip: true);
        else
        {
            Draw(32 + 8 + aw, 52, aw, 12, slim ? 1 : 0, 8);
            if (opt.LeftSleeve) Draw(48 + 8 + aw, 52, aw, 12, slim ? 1 : 0, 8);
        }
        Draw(rightArmX, 20, aw, 12, 12, 8);
        if (!legacy && opt.RightSleeve) Draw(rightArmX, 36, aw, 12, 12, 8);

        if (legacy) Draw(12, 20, 4, 12, 4, 20, flip: true);
        else
        {
            Draw(28, 52, 4, 12, 4, 20);
            if (opt.LeftPants) Draw(12, 52, 4, 12, 4, 20);
        }
        Draw(12, 20, 4, 12, 8, 20);
        if (!legacy && opt.RightPants) Draw(12, 36, 4, 12, 8, 20);
        return canvas;
    }

    /// <summary>Chibi: full-size head on a half-size body (torso 4x6, arms 2x6, legs 2x4).</summary>
    public static Image<Rgba32> Mini(Image<Rgba32> skin, int size, bool slim, Tiny3DRenderer.Options opt, bool back = false)
    {
        using var full = back ? ComposeBack(skin, slim, opt) : ComposeFront(skin, slim, opt);
        var canvas = new Image<Rgba32>(10, 20);

        void Put(Rectangle src, int w, int h, int dx, int dy)
        {
            using var piece = full.Clone(c => c.Crop(src).Resize(new ResizeOptions { Size = new Size(w, h), Sampler = KnownResamplers.Box, Mode = ResizeMode.Stretch }));
            canvas.Mutate(c => c.DrawImage(piece, new Point(dx, dy), 1f));
        }

        Put(new Rectangle(4, 0, 8, 8), 8, 8, 1, 1);
        Put(new Rectangle(4, 8, 8, 12), 4, 6, 3, 9);
        Put(new Rectangle(slim ? 1 : 0, 8, slim ? 3 : 4, 12), 2, 6, 1, 9);
        Put(new Rectangle(12, 8, slim ? 3 : 4, 12), 2, 6, 7, 9);
        Put(new Rectangle(4, 20, 4, 12), 2, 4, 3, 15);
        Put(new Rectangle(8, 20, 4, 12), 2, 4, 5, 15);

        return ToSquare(canvas, size);
    }

    private const int DropsW = 28, DropsH = 32;
    private const double DropsFigure = 0.88; // figure height as a share of the canvas

    /// <summary>
    /// Drops style: a 28x32 chunk grid built straight from skin pixels (squished face, shaded head side, squat body),
    /// then scaled to the canvas with nearest neighbour. Port of the mc-tools.net avatar maker algorithm.
    /// </summary>
    public static Image<Rgba32> Drops(Image<Rgba32> skin, int size, bool slim, Tiny3DRenderer.Options opt, bool back = false)
    {
        var legacy = skin.Height <= 32;
        var g = new Rgba32[DropsW * DropsH];

        Rgba32 Px(int x, int y) => x >= 0 && y >= 0 && x < skin.Width && y < skin.Height ? skin[x, y] : default;
        static Rgba32 Shade(Rgba32 c, double f) =>
            f == 1 ? c : new Rgba32((byte)Math.Round(c.R * f), (byte)Math.Round(c.G * f), (byte)Math.Round(c.B * f), c.A);
        void Set(int x, int y, Rgba32 c) { if (x >= 0 && y >= 0 && x < DropsW && y < DropsH) g[y * DropsW + x] = c; }
        Rgba32 Get(int x, int y) => g[y * DropsW + x];

        // Stretches skin rect (sx0..sx1, sy0..sy1) over chunk rect (c0..c1, r0..r1).
        void Fill(int c0, int r0, int c1, int r1, int sx0, int sy0, int sx1, int sy1, double factor = 1, bool flip = false, bool overlay = false)
        {
            int dw = c1 - c0, dh = r1 - r0, sw = sx1 - sx0, sh = sy1 - sy0;
            for (var dy = 0; dy < dh; dy++)
                for (var dx = 0; dx < dw; dx++)
                {
                    var srcDx = flip ? dw - 1 - dx : dx;
                    var p = Px(sx0 + srcDx * sw / dw, sy0 + dy * sh / dh);
                    if (overlay && p.A == 0) continue;
                    Set(c0 + dx, r0 + dy, Shade(p, factor));
                }
        }

        // Face columns are stretched unevenly: the centre columns stay narrow so the face reads as turned.
        void FillFace(int c0, int r0, int c1, int r1, int sx0, int sy0, int sy1, bool overlay)
        {
            int[] widths = { 2, 2, 2, 1, 1, 2, 2, 2 };
            int dh = r1 - r0, sh = sy1 - sy0, dx = 0;
            for (var i = 0; i < 8; i++)
            {
                for (var dy = 0; dy < dh; dy++)
                {
                    var p = Px(sx0 + i, sy0 + dy * sh / dh);
                    if (overlay && p.A == 0) continue;
                    for (var k = 0; k < widths[i]; k++) Set(c0 + dx + k, r0 + dy, p);
                }
                dx += widths[i];
            }
        }

        void Edge(int c0, int r0, int c1, int r1, double f = 0.7)
        {
            for (var x = c0; x < c1; x++)
            {
                Set(x, r0, Shade(Get(x, r0), f));
                Set(x, r1 - 1, Shade(Get(x, r1 - 1), f));
            }
            for (var y = r0 + 1; y < r1 - 1; y++)
            {
                Set(c0, y, Shade(Get(c0, y), f));
                Set(c1 - 1, y, Shade(Get(c1 - 1, y), f));
            }
        }

        // Source rects differ between the front and the back of the skin; screen-left limbs are the
        // player's right ones from the front and the left ones from the back.
        var aw = slim ? 3 : 4;
        int fw = back ? aw : 4;                       // arm face width in the skin
        int rArmX = back ? 40 + 8 + aw : 44;          // right arm face (base layer; overlay is +16 rows)
        int lArmX = back ? 32 + 8 + aw : 36;          // left arm face, non-legacy base
        int lSleeveX = back ? 48 + 8 + aw : 52;       // left sleeve face, non-legacy
        int rLegX = back ? 12 : 4, lLegX = back ? 28 : 20, lPantsX = back ? 12 : 4;
        int torsoX = back ? 32 : 20;
        int faceX = back ? 24 : 8, hatFaceX = back ? 56 : 40;
        int sideX = back ? 0 : 16, hatSideX = back ? 32 : 48;

        // Arm / leg drawn into chunk columns: main block plus a one-row foot strip.
        void Limb(int c0, int c1, int r0, int rMain, int rEnd, int sx, int sw, int sy, bool flip = false, bool overlay = false, int syEnd = 0)
        {
            var h = syEnd == 0 ? 12 : syEnd;
            Fill(c0, r0, c1, rMain, sx, sy, sx + sw, sy + h - 1, 1, flip, overlay);
            Fill(c0, rMain, c1, rEnd, sx, sy + h - 1, sx + sw, sy + h, 1, flip, overlay);
        }

        // Base layer
        FillFace(2, 5, 16, 21, faceX, 8, 16, false);
        Fill(16, 5, 24, 21, sideX, 8, sideX + 8, 16, 0.78);
        Fill(6, 21, 17, 25, torsoX, 20, torsoX + 8, 32);
        if (!back)
        {
            Limb(3, 6, 21, 25, 26, rArmX, fw, 20);
            if (legacy) Limb(17, 24, 21, 25, 26, rArmX, fw, 20, flip: true);
            else Limb(17, 24, 21, 25, 26, lArmX, fw, 52);
        }
        else
        {
            if (legacy) Limb(3, 6, 21, 25, 26, rArmX, fw, 20, flip: true);
            else Limb(3, 6, 21, 25, 26, lArmX, fw, 52);
            Limb(17, 24, 21, 25, 26, rArmX, fw, 20);
        }
        for (var cy = 21; cy < 26; cy++)
            for (var cx = 21; cx < 24; cx++)
                Set(cx, cy, Shade(Get(cx, cy), 0.88));

        // Legs: screen-left chunk 6..12, screen-right 12..17.
        if (!back)
        {
            Limb(6, 12, 25, 27, 28, rLegX, 4, 20);
            if (legacy) Limb(12, 17, 25, 27, 28, rLegX, 4, 20, flip: true);
            else Limb(12, 17, 25, 27, 28, lLegX, 4, 52);
        }
        else
        {
            if (legacy) Limb(6, 12, 25, 27, 28, rLegX, 4, 20, flip: true);
            else Limb(6, 12, 25, 27, 28, lLegX, 4, 52);
            Limb(12, 17, 25, 27, 28, rLegX, 4, 20);
        }
        Fill(17, 26, 19, 27, rLegX, 20, rLegX + 4, 31, 0.82);
        Fill(17, 27, 19, 28, rLegX, 31, rLegX + 4, 32, 0.82);

        Edge(2, 5, 16, 21);
        Edge(16, 5, 24, 21);
        Edge(3, 21, 6, 26);
        Edge(17, 21, 24, 26);
        Edge(6, 25, 12, 28);
        Edge(12, 25, 17, 28);

        // Second layers, each switchable
        if (opt.Hat && !HatFullyOpaque(skin))
        {
            FillFace(2, 5, 16, 21, hatFaceX, 8, 16, true);
            Fill(17, 5, 25, 21, hatSideX, 8, hatSideX + 8, 16, 0.78, overlay: true);
        }
        if (opt.Jacket) Fill(6, 21, 17, 25, torsoX, 36, torsoX + 8, 48, overlay: true);

        // Overlay of the player's right arm / left arm (second layer rows are 36..48, left sleeve 52..64).
        void RSleeve(int c0, int c1) { if (opt.RightSleeve) Limb(c0, c1, 21, 25, 26, rArmX, fw, 36, overlay: true); }
        void LSleeve(int c0, int c1)
        {
            if (!opt.LeftSleeve) return;
            if (legacy) Limb(c0, c1, 21, 25, 26, rArmX, fw, 36, flip: true, overlay: true);
            else Limb(c0, c1, 21, 25, 26, lSleeveX, fw, 52, overlay: true);
        }
        void RPants(int c0, int c1) { if (opt.RightPants) Limb(c0, c1, 25, 27, 28, rLegX, 4, 36, overlay: true); }
        void LPants(int c0, int c1)
        {
            if (!opt.LeftPants) return;
            if (legacy) Limb(c0, c1, 25, 27, 28, rLegX, 4, 36, flip: true, overlay: true);
            else Limb(c0, c1, 25, 27, 28, lPantsX, 4, 52, overlay: true);
        }
        if (!back) { RSleeve(3, 6); LSleeve(17, 24); RPants(6, 12); LPants(12, 17); }
        else { LSleeve(3, 6); RSleeve(17, 24); LPants(6, 12); RPants(12, 17); }
        // The leg strip peeking out behind the body is the right leg, so it carries the right pants layer too.
        if (opt.RightPants)
        {
            Fill(17, 26, 19, 27, rLegX, 36, rLegX + 4, 47, 0.82, overlay: true);
            Fill(17, 27, 19, 28, rLegX, 47, rLegX + 4, 48, 0.82, overlay: true);
        }

        // Scale the grid onto a square canvas, centred, figure height = 88% of the canvas.
        var scale = size * DropsFigure / DropsH;
        double startX = (size - DropsW * scale) / 2, startY = (size - DropsH * scale) / 2;
        var img = new Image<Rgba32>(size, size);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var gx = (int)Math.Floor((x + 0.5 - startX) / scale);
                var gy = (int)Math.Floor((y + 0.5 - startY) / scale);
                if (gx >= 0 && gy >= 0 && gx < DropsW && gy < DropsH)
                    img[x, y] = g[gy * DropsW + gx];
            }
        return img;
    }

    private static Image<Rgba32> ToSquare(Image<Rgba32> art, int size)
    {
        var side = Math.Max(art.Width, art.Height);
        var sq = new Image<Rgba32>(side, side);
        sq.Mutate(c => c.DrawImage(art, new Point((side - art.Width) / 2, (side - art.Height) / 2), 1f));
        art.Dispose();
        sq.Mutate(c => c.Resize(new ResizeOptions { Size = new Size(size, size), Sampler = KnownResamplers.NearestNeighbor }));
        return sq;
    }

    private static byte C(double v) => (byte)Math.Clamp(v, 0, 255);

    private static bool HatFullyOpaque(Image<Rgba32> skin)
    {
        for (var y = 8; y < 16; y++)
            for (var x = 40; x < 48; x++)
                if (x >= skin.Width || y >= skin.Height || skin[x, y].A != 255) return false;
        return true;
    }
}
