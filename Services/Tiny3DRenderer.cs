using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MegaSkins.Services;

/// <summary>
/// Renders a skin as a stylized big-head 3D bust on a transparent background, using a small
/// software rasterizer (no GPU). Port of tinybrickboy/mcskin-api internal/render/tiny3d.go (MIT).
/// The camera is fixed so every avatar is rendered from the same angle.
/// </summary>
public static class Tiny3DRenderer
{
    private const double CamElev = 33, CamAzim = -38, CamFov = 32; // degrees
    private const int Supersample = 3;
    private const int Atlas = 64;
    private const double PoseHeadPitch = -0.13, PoseLegR = -0.28, PoseLegL = 0.0;
    private static readonly double[] Target = { 0, 9.5, 0 };
    private const double Radius = 14.0;

    /// <summary>Camera angles in degrees: yaw turns around the character, pitch looks down (+) or up (-).</summary>
    public readonly record struct View(double? Yaw = null, double? Pitch = null);

    private const double IsoElev = 35.264, IsoAzim = -45; // true isometric: atan(1/sqrt 2)

    /// <summary>Which second-layer (overlay) parts to draw, and the supersampling level used for antialiasing.</summary>
    public readonly record struct Options(
        bool Hat = true, bool Jacket = true,
        bool LeftSleeve = true, bool RightSleeve = true,
        bool LeftPants = true, bool RightPants = true,
        int Antialias = Supersample);

    private enum Mode { BigHead, Head, IsoBust, IsoBody }

    /// <summary>Big-head bust, perspective camera (default angle is fixed; <paramref name="view"/> overrides it).</summary>
    public static Image<Rgba32> Render(Image<Rgba32> skin, int size, bool slim, View view = default, Options? opt = null) =>
        RenderCore(skin, size, slim, view.Yaw ?? CamAzim, view.Pitch ?? CamElev, Mode.BigHead, opt ?? new Options());

    /// <summary>Head only, orthographic camera. Defaults to the classic isometric angle.</summary>
    public static Image<Rgba32> RenderIsometricHead(Image<Rgba32> skin, int size, bool slim, View view = default, Options? opt = null) =>
        RenderCore(skin, size, slim, view.Yaw ?? IsoAzim, view.Pitch ?? IsoElev, Mode.Head, opt ?? new Options());

    /// <summary>Head, shoulders and upper arms with true proportions, orthographic camera.</summary>
    public static Image<Rgba32> RenderIsometricBust(Image<Rgba32> skin, int size, bool slim, View view = default, Options? opt = null) =>
        RenderCore(skin, size, slim, view.Yaw ?? IsoAzim, view.Pitch ?? IsoElev, Mode.IsoBust, opt ?? new Options());

    /// <summary>Full standing body with true proportions, orthographic camera.</summary>
    public static Image<Rgba32> RenderIsometricBody(Image<Rgba32> skin, int size, bool slim, View view = default, Options? opt = null) =>
        RenderCore(skin, size, slim, view.Yaw ?? IsoAzim, view.Pitch ?? IsoElev, Mode.IsoBody, opt ?? new Options());

    private static Image<Rgba32> RenderCore(Image<Rgba32> skin, int size, bool slim, double camAzim, double camElev, Mode mode, Options opt)
    {
        var isometric = mode != Mode.BigHead;
        var outSize = Math.Clamp(size, 64, 2048);
        // Keep the supersampled buffer under 2048 px a side: cost grows with its area, so antialiasing
        // a very large render is scaled back instead of costing several times more than a normal one.
        int ss = Math.Max(1, Math.Min(Math.Clamp(opt.Antialias, 1, 4), 2048 / outSize)), w = outSize * ss, h = outSize * ss;

        var tex = new Texture(skin);
        var legacy = skin.Height <= 32;
        var opaqueHat = HatFullyOpaque(skin);
        var parts = mode switch
        {
            Mode.Head => BuildHeadParts(opaqueHat || !opt.Hat),
            Mode.IsoBust => BuildIsoParts(slim, legacy, opaqueHat, opt, bust: true),
            Mode.IsoBody => BuildIsoParts(slim, legacy, opaqueHat, opt, bust: false),
            _ => BuildParts(slim, legacy, opaqueHat, opt)
        };
        var (isoTargetY, isoHalf) = mode switch { Mode.IsoBust => (25.0, 10.0), Mode.IsoBody => (16.0, 17.5), _ => (0.0, 8.4) };

        var elev = Deg(camElev);
        var azim = Deg(camAzim);
        var fov = Deg(CamFov);
        var target = isometric ? new double[] { 0, isoTargetY, 0 } : Target;
        var dist = isometric ? 60 : Radius / Math.Sin(fov / 2) * 1.05;
        var eye = new[]
        {
            target[0] + dist * Math.Cos(elev) * Math.Sin(azim),
            target[1] + dist * Math.Sin(elev),
            target[2] + dist * Math.Cos(elev) * Math.Cos(azim)
        };
        var view = LookAt(eye, target, new double[] { 0, 1, 0 });
        // Ortho half-extent covers the hat cube's bounding sphere (4.65 * sqrt 3) at any angle.
        var proj = isometric ? Ortho(isoHalf, 1, 200) : Perspective(fov, (double)w / h, 0.1, 1000);

        var color = new byte[w * h * 4];
        var zbuf = new double[w * h];
        Array.Fill(zbuf, double.PositiveInfinity);
        var light = Norm(new[] { -0.45, 0.85, 0.55 });
        const double amb = 0.5, dif = 0.55;

        foreach (var part in parts)
        {
            var g = part.Geometry;
            var vcount = g.Positions.Count / 3;
            var wp = new double[vcount][];
            var wn = new double[vcount][];
            for (var i = 0; i < vcount; i++)
            {
                wp[i] = TPoint(part.Matrix, g.Positions[i * 3], g.Positions[i * 3 + 1], g.Positions[i * 3 + 2]);
                wn[i] = Norm(TDir(part.Matrix, g.Normals[i * 3], g.Normals[i * 3 + 1], g.Normals[i * 3 + 2]));
            }

            for (var t = 0; t < g.Indices.Count; t += 3)
            {
                var tri = new[] { g.Indices[t], g.Indices[t + 1], g.Indices[t + 2] };
                var verts = new Vertex[3];
                for (var j = 0; j < 3; j++)
                {
                    var vi = tri[j];
                    var cv = TPoint(view, wp[vi][0], wp[vi][1], wp[vi][2]);
                    var cp = TPoint(proj, cv[0], cv[1], cv[2]);
                    var cw = cp[3] == 0 ? 1e-6 : cp[3];
                    verts[j] = new Vertex(
                        (cp[0] / cw * 0.5 + 0.5) * w,
                        (1 - (cp[1] / cw * 0.5 + 0.5)) * h,
                        cp[2] / cw,
                        1 / cw,
                        g.Uvs[vi * 2],
                        g.Uvs[vi * 2 + 1]);
                }

                var nrm = wn[tri[0]];
                var p0 = wp[tri[0]];
                var te = Norm(new[] { eye[0] - p0[0], eye[1] - p0[1], eye[2] - p0[2] });
                if (Dot(nrm, te) < 0)
                    nrm = new[] { -nrm[0], -nrm[1], -nrm[2] };
                var shade = amb + dif * Math.Max(0, Dot(nrm, light));
                Raster(verts, color, zbuf, w, h, tex, shade, part.Mask);
            }
        }

        var img = new Image<Rgba32>(outSize, outSize);
        var n = ss * ss;
        for (var y = 0; y < outSize; y++)
        {
            for (var x = 0; x < outSize; x++)
            {
                int r = 0, gn = 0, b = 0, a = 0;
                for (var dy = 0; dy < ss; dy++)
                {
                    for (var dx = 0; dx < ss; dx++)
                    {
                        var si = ((y * ss + dy) * w + (x * ss + dx)) * 4;
                        r += color[si];
                        gn += color[si + 1];
                        b += color[si + 2];
                        a += color[si + 3];
                    }
                }
                img[x, y] = new Rgba32((byte)(r / n), (byte)(gn / n), (byte)(b / n), (byte)(a / n));
            }
        }
        return img;
    }

    /// <summary>A fully opaque hat layer is a legacy-skin artifact (unused layer filled black), not a real hat.</summary>
    private static bool HatFullyOpaque(Image<Rgba32> skin)
    {
        for (var y = 8; y < 16; y++)
            for (var x = 40; x < 48; x++)
                if (x >= skin.Width || y >= skin.Height || skin[x, y].A != 255)
                    return false;
        return true;
    }

    // ------------------------------------------------------------ character

    private static List<Part> BuildHeadParts(bool opaqueHat)
    {
        var id = Translate(0, 0, 0);
        var parts = new List<Part> { new(Box(new[] { 8.5, 8.5, 8.5 }, new double[] { 0, 0 }, new double[] { 8, 8, 8 }), id, false) };
        if (!opaqueHat)
            parts.Add(new Part(Box(new[] { 9.3, 9.3, 9.3 }, new double[] { 32, 0 }, new double[] { 8, 8, 8 }), id, true));
        return parts;
    }

    private sealed record Part(Geometry Geometry, double[] Matrix, bool Mask);

    private static List<Part> BuildParts(bool slim, bool legacy, bool opaqueHat, Options opt)
    {
        double armW = 3.0, armX = 5.0, sleeveW = 3.5, armTexW = 4.0;
        if (slim)
        {
            armW = 2.5; armX = 4.75; sleeveW = 3.0; armTexW = 3.0;
        }

        var headM = Mul(Mul(Translate(0, 13, 0), RotX(PoseHeadPitch)), Translate(0, 4.25, 0));
        var legRM = Mul(Mul(Translate(-1.5, 6, 0), RotX(PoseLegR)), Translate(0, -3, 0));
        var legLM = Mul(Mul(Translate(1.5, 6, 0), RotX(PoseLegL)), Translate(0, -3, 0));

        Part Mk(double[] size, double[] origin, double[] texSize, double[] m, bool mask) =>
            new(Box(size, origin, texSize), m, mask);

        // Legacy skins have no left-limb region, so reuse the right limbs.
        double[] leftArmTex = { 32, 48 }, leftSleeveTex = { 48, 48 }, leftLegTex = { 16, 48 }, leftLegOverTex = { 0, 48 };
        if (legacy)
        {
            leftArmTex = new double[] { 40, 16 };
            leftSleeveTex = new double[] { 40, 16 };
            leftLegTex = new double[] { 0, 16 };
            leftLegOverTex = new double[] { 0, 16 };
        }

        var parts = new List<Part> { Mk(new[] { 8.5, 8.5, 8.5 }, new double[] { 0, 0 }, new double[] { 8, 8, 8 }, headM, false) };
        if (!opaqueHat && opt.Hat)
            parts.Add(Mk(new[] { 9.3, 9.3, 9.3 }, new double[] { 32, 0 }, new double[] { 8, 8, 8 }, headM, true));

        var torso = Translate(0, 9.5, 0);
        parts.Add(Mk(new[] { 7.0, 7.0, 3.5 }, new double[] { 16, 16 }, new double[] { 8, 12, 4 }, torso, false));
        if (!legacy && opt.Jacket)
            parts.Add(Mk(new[] { 7.6, 7.6, 4.1 }, new double[] { 16, 32 }, new double[] { 8, 12, 4 }, torso, true));

        var armTex = new[] { armTexW, 12, 4 };
        var rArm = Translate(-armX, 9.75, 0);
        var lArm = Translate(armX, 9.75, 0);
        parts.Add(Mk(new[] { armW, 6.5, armW }, new double[] { 40, 16 }, armTex, rArm, false));
        if (!legacy && opt.RightSleeve)
            parts.Add(Mk(new[] { sleeveW, 7, sleeveW }, new double[] { 40, 32 }, armTex, rArm, true));
        parts.Add(Mk(new[] { armW, 6.5, armW }, leftArmTex, armTex, lArm, false));
        if (!legacy && opt.LeftSleeve)
            parts.Add(Mk(new[] { sleeveW, 7, sleeveW }, leftSleeveTex, armTex, lArm, true));

        var legTex = new double[] { 4, 12, 4 };
        parts.Add(Mk(new[] { 3.0, 6.0, 3.0 }, new double[] { 0, 16 }, legTex, legRM, false));
        if (!legacy && opt.RightPants)
            parts.Add(Mk(new[] { 3.3, 6.4, 3.3 }, new double[] { 0, 32 }, legTex, legRM, true));
        parts.Add(Mk(new[] { 3.0, 6.0, 3.0 }, leftLegTex, legTex, legLM, false));
        if (!legacy && opt.LeftPants)
            parts.Add(Mk(new[] { 3.3, 6.4, 3.3 }, leftLegOverTex, legTex, legLM, true));
        return parts;
    }

    /// <summary>
    /// True-proportion (8x8x8 head, 8x12x4 torso, 4x12x4 limbs) standing model. With <paramref name="bust"/> the
    /// torso and arms stop halfway down, and the cut faces are textured from the top of their skin region.
    /// </summary>
    private static List<Part> BuildIsoParts(bool slim, bool legacy, bool opaqueHat, Options opt, bool bust)
    {
        var armW = slim ? 3.0 : 4.0;
        var armCx = 4 + armW / 2;
        var armTex = new[] { armW, 12, 4 };
        var keep = bust ? 0.5 : 1.0;
        var parts = new List<Part>();

        // top = world y of the part's top edge; full = untrimmed height. Trims from the bottom.
        void Add(double w, double full, double d, double cx, double top, double[] origin, double[] texSize, bool mask)
        {
            var h = full * keep;
            parts.Add(new Part(Box(new[] { w, h, d }, origin, texSize, keep), Translate(cx, top - h / 2, 0), mask));
        }

        double[] leftArmTex = { 32, 48 }, leftSleeveTex = { 48, 48 }, leftLegTex = { 16, 48 }, leftLegOverTex = { 0, 48 };
        if (legacy)
        {
            leftArmTex = new double[] { 40, 16 }; leftSleeveTex = new double[] { 40, 16 };
            leftLegTex = new double[] { 0, 16 }; leftLegOverTex = new double[] { 0, 16 };
        }

        // Head (unaffected by the trim)
        parts.Add(new Part(Box(new[] { 8.0, 8, 8 }, new double[] { 0, 0 }, new double[] { 8, 8, 8 }), Translate(0, 28, 0), false));
        if (!opaqueHat && opt.Hat)
            parts.Add(new Part(Box(new[] { 9.0, 9, 9 }, new double[] { 32, 0 }, new double[] { 8, 8, 8 }), Translate(0, 28, 0), true));

        Add(8, 12, 4, 0, 24, new double[] { 16, 16 }, new double[] { 8, 12, 4 }, false);
        if (!legacy && opt.Jacket)
            Add(8.5, 12.5, 4.5, 0, 24.25, new double[] { 16, 32 }, new double[] { 8, 12, 4 }, true);

        Add(armW, 12, 4, -armCx, 24, new double[] { 40, 16 }, armTex, false);
        if (!legacy && opt.RightSleeve)
            Add(armW + 0.5, 12.5, 4.5, -armCx, 24.25, new double[] { 40, 32 }, armTex, true);
        Add(armW, 12, 4, armCx, 24, leftArmTex, armTex, false);
        if (!legacy && opt.LeftSleeve)
            Add(armW + 0.5, 12.5, 4.5, armCx, 24.25, leftSleeveTex, armTex, true);

        if (!bust)
        {
            var legTex = new double[] { 4, 12, 4 };
            Add(4, 12, 4, -2, 12, new double[] { 0, 16 }, legTex, false);
            if (!legacy && opt.RightPants)
                Add(4.5, 12.5, 4.5, -2, 12.25, new double[] { 0, 32 }, legTex, true);
            Add(4, 12, 4, 2, 12, leftLegTex, legTex, false);
            if (!legacy && opt.LeftPants)
                Add(4.5, 12.5, 4.5, 2, 12.25, leftLegOverTex, legTex, true);
        }
        return parts;
    }

    // ------------------------------------------------------------- geometry

    private sealed class Geometry
    {
        public readonly List<double> Positions = new(), Normals = new(), Uvs = new();
        public readonly List<int> Indices = new();
    }

    /// <summary>Box mesh whose face UVs come from a Minecraft-style skin atlas region.</summary>
    private static Geometry Box(double[] size, double[] texOrigin, double[] texSize, double keep = 1)
    {
        double w = size[0], h = size[1], d = size[2];
        double a = w / 2, b = h / 2, c = d / 2;
        double u0 = texOrigin[0], v0 = texOrigin[1];
        double tw = texSize[0], th = texSize[1], td = texSize[2];

        // normal, 4 vertices, atlas rect (x, y, w, h)
        var faces = new (double[] N, double[][] V, double[] R)[]
        {
            (new double[] { 0, 0, 1 }, new[] { new[] { -a, b, c }, new[] { a, b, c }, new[] { a, -b, c }, new[] { -a, -b, c } }, new[] { u0 + td, v0 + td, tw, th }),
            (new double[] { 0, 0, -1 }, new[] { new[] { a, b, -c }, new[] { -a, b, -c }, new[] { -a, -b, -c }, new[] { a, -b, -c } }, new[] { u0 + 2 * td + tw, v0 + td, tw, th }),
            (new double[] { 1, 0, 0 }, new[] { new[] { a, b, c }, new[] { a, b, -c }, new[] { a, -b, -c }, new[] { a, -b, c } }, new[] { u0 + td + tw, v0 + td, td, th }),
            (new double[] { -1, 0, 0 }, new[] { new[] { -a, b, -c }, new[] { -a, b, c }, new[] { -a, -b, c }, new[] { -a, -b, -c } }, new[] { u0, v0 + td, td, th }),
            (new double[] { 0, 1, 0 }, new[] { new[] { -a, b, -c }, new[] { a, b, -c }, new[] { a, b, c }, new[] { -a, b, c } }, new[] { u0 + td, v0, tw, td }),
            (new double[] { 0, -1, 0 }, new[] { new[] { -a, -b, c }, new[] { a, -b, c }, new[] { a, -b, -c }, new[] { -a, -b, -c } }, new[] { u0 + td + tw, v0, tw, td }),
        };

        var g = new Geometry();
        var k = 0;
        foreach (var (n, v, r0) in faces)
        {
            // Trimmed boxes show only the top part of their side faces.
            var r = r0;
            if (keep < 1 && n[1] == 0) r = new[] { r[0], r[1], r[2], r[3] * keep };
            double uL = r[0] / Atlas, uR = (r[0] + r[2]) / Atlas;
            double vT = r[1] / Atlas, vB = (r[1] + r[3]) / Atlas;
            var fuv = new[] { new[] { uL, vT }, new[] { uR, vT }, new[] { uR, vB }, new[] { uL, vB } };
            for (var i = 0; i < 4; i++)
            {
                g.Positions.AddRange(v[i]);
                g.Normals.AddRange(n);
                g.Uvs.AddRange(fuv[i]);
            }
            g.Indices.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            k += 4;
        }
        return g;
    }

    // --------------------------------------------------------------- texture

    private sealed class Texture
    {
        private readonly byte[] _data = new byte[Atlas * Atlas * 4];

        public Texture(Image<Rgba32> img)
        {
            for (var y = 0; y < Math.Min(img.Height, Atlas); y++)
            {
                for (var x = 0; x < Math.Min(img.Width, Atlas); x++)
                {
                    var p = img[x, y];
                    var i = (y * Atlas + x) * 4;
                    _data[i] = p.R; _data[i + 1] = p.G; _data[i + 2] = p.B; _data[i + 3] = p.A;
                }
            }
        }

        public (byte R, byte G, byte B, byte A) Sample(double u, double v)
        {
            var x = Math.Clamp((int)Math.Floor(u * Atlas), 0, Atlas - 1);
            var y = Math.Clamp((int)Math.Floor(v * Atlas), 0, Atlas - 1);
            var i = (y * Atlas + x) * 4;
            return (_data[i], _data[i + 1], _data[i + 2], _data[i + 3]);
        }
    }

    // ------------------------------------------------------------ rasterizer

    private readonly record struct Vertex(double Sx, double Sy, double Z, double Iw, double U, double V);

    private static void Raster(Vertex[] v, byte[] color, double[] zbuf, int w, int h, Texture tex, double shade, bool mask)
    {
        Vertex a = v[0], b = v[1], c = v[2];
        var minX = Math.Clamp((int)Math.Floor(Math.Min(a.Sx, Math.Min(b.Sx, c.Sx))), 0, w - 1);
        var maxX = Math.Clamp((int)Math.Ceiling(Math.Max(a.Sx, Math.Max(b.Sx, c.Sx))), 0, w - 1);
        var minY = Math.Clamp((int)Math.Floor(Math.Min(a.Sy, Math.Min(b.Sy, c.Sy))), 0, h - 1);
        var maxY = Math.Clamp((int)Math.Ceiling(Math.Max(a.Sy, Math.Max(b.Sy, c.Sy))), 0, h - 1);

        var area = (b.Sx - a.Sx) * (c.Sy - a.Sy) - (b.Sy - a.Sy) * (c.Sx - a.Sx);
        if (Math.Abs(area) < 1e-9) return;
        var inv = 1 / area;

        for (var y = minY; y <= maxY; y++)
        {
            var py = y + 0.5;
            for (var x = minX; x <= maxX; x++)
            {
                var px = x + 0.5;
                var w0 = ((b.Sx - px) * (c.Sy - py) - (b.Sy - py) * (c.Sx - px)) * inv;
                var w1 = ((c.Sx - px) * (a.Sy - py) - (c.Sy - py) * (a.Sx - px)) * inv;
                var w2 = 1 - w0 - w1;
                if ((w0 < 0 || w1 < 0 || w2 < 0) && (w0 > 0 || w1 > 0 || w2 > 0)) continue;

                var z = w0 * a.Z + w1 * b.Z + w2 * c.Z;
                var zi = y * w + x;
                if (z >= zbuf[zi]) continue;

                var iw = w0 * a.Iw + w1 * b.Iw + w2 * c.Iw;
                var u = (w0 * a.U * a.Iw + w1 * b.U * b.Iw + w2 * c.U * c.Iw) / iw;
                var vv = (w0 * a.V * a.Iw + w1 * b.V * b.Iw + w2 * c.V * c.Iw) / iw;
                var (tr, tg, tb, ta) = tex.Sample(u, vv);
                if (mask && ta < 128) continue;

                zbuf[zi] = z;
                var ci = zi * 4;
                color[ci] = Clamp8(tr * shade);
                color[ci + 1] = Clamp8(tg * shade);
                color[ci + 2] = Clamp8(tb * shade);
                color[ci + 3] = 255;
            }
        }
    }

    private static byte Clamp8(double f) => (byte)Math.Clamp(f, 0, 255);

    // ---------------------------------------------------------------- linear algebra (column-major 4x4)

    private static double Deg(double d) => d * Math.PI / 180;

    private static double[] Mul(double[] a, double[] b)
    {
        var o = new double[16];
        for (var c = 0; c < 4; c++)
            for (var r = 0; r < 4; r++)
            {
                double s = 0;
                for (var k = 0; k < 4; k++) s += a[k * 4 + r] * b[c * 4 + k];
                o[c * 4 + r] = s;
            }
        return o;
    }

    private static double[] Translate(double x, double y, double z) =>
        new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1 };

    private static double[] RotX(double a)
    {
        double c = Math.Cos(a), s = Math.Sin(a);
        return new[] { 1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1.0 };
    }

    private static double[] TPoint(double[] m, double x, double y, double z) => new[]
    {
        m[0] * x + m[4] * y + m[8] * z + m[12],
        m[1] * x + m[5] * y + m[9] * z + m[13],
        m[2] * x + m[6] * y + m[10] * z + m[14],
        m[3] * x + m[7] * y + m[11] * z + m[15]
    };

    private static double[] TDir(double[] m, double x, double y, double z) => new[]
    {
        m[0] * x + m[4] * y + m[8] * z,
        m[1] * x + m[5] * y + m[9] * z,
        m[2] * x + m[6] * y + m[10] * z
    };

    private static double[] Perspective(double fovy, double aspect, double near, double far)
    {
        var f = 1 / Math.Tan(fovy / 2);
        var nf = 1 / (near - far);
        return new[] { f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (far + near) * nf, -1, 0, 0, 2 * far * near * nf, 0 };
    }

    private static double[] Ortho(double half, double near, double far)
    {
        var nf = 1 / (near - far);
        return new[] { 1 / half, 0, 0, 0, 0, 1 / half, 0, 0, 0, 0, 2 * nf, 0, 0, 0, (far + near) * nf, 1.0 };
    }

    private static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
    private static double[] Cross(double[] a, double[] b) =>
        new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static double[] Norm(double[] a)
    {
        var l = Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
        if (l == 0) l = 1;
        return new[] { a[0] / l, a[1] / l, a[2] / l };
    }

    private static double[] LookAt(double[] eye, double[] center, double[] up)
    {
        var z = Norm(Sub(eye, center));
        var x = Norm(Cross(up, z));
        var y = Cross(z, x);
        return new[]
        {
            x[0], y[0], z[0], 0,
            x[1], y[1], z[1], 0,
            x[2], y[2], z[2], 0,
            -Dot(x, eye), -Dot(y, eye), -Dot(z, eye), 1
        };
    }
}
