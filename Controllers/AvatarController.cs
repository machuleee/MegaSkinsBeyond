using MegaSkins.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace MegaSkins.Controllers;

[ApiController]
[Route("")]
public class AvatarController : ControllerBase
{
    private readonly ISkinService _skinService;
    private readonly IImageProcessingService _imageProcessingService;
    private readonly RenderCache _renderCache;

    /// <summary><c>?default=404</c> returns 404 for unknown players instead of the default skin.</summary>
    private bool NotFoundIfUnknown => Request.Query["default"].FirstOrDefault() == "404";

    /// <summary>Optional <c>?priority=</c> source order, e.g. 213 tries Ely.by, then Mojang, then TLauncher.</summary>
    private string? Priority => Request.Query["priority"].FirstOrDefault();

    private const float MinScale = 0.1f, MaxScale = 4f;
    private const int MaxOffset = 2048;

    /// <summary>
    /// Reads <c>?scale=</c> (0.1 to 4, default 1) and <c>?x=</c> / <c>?y=</c> (pixel offsets, default 0; +x right, +y down).
    /// </summary>
    private bool TryGetFrame(out float scale, out int dx, out int dy, out string error)
    {
        scale = 1f; dx = 0; dy = 0; error = "";
        var ci = System.Globalization.CultureInfo.InvariantCulture;

        var rawScale = Request.Query["scale"].FirstOrDefault();
        if (!string.IsNullOrEmpty(rawScale)
            && (!float.TryParse(rawScale, System.Globalization.NumberStyles.Float, ci, out scale)
                || float.IsNaN(scale) || scale < MinScale || scale > MaxScale))
        {
            error = $"Invalid scale. Use a number from {MinScale} to {MaxScale}.";
            return false;
        }

        if (!TryGetOffset("x", out dx, out error) || !TryGetOffset("y", out dy, out error))
            return false;

        return true;
    }

    private bool TryGetOffset(string name, out int value, out string error)
    {
        value = 0; error = "";
        var raw = Request.Query[name].FirstOrDefault();
        if (string.IsNullOrEmpty(raw))
            return true;

        if (!int.TryParse(raw, System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture, out value)
            || value < -MaxOffset || value > MaxOffset)
        {
            error = $"Invalid {name}. Use a whole number of pixels from -{MaxOffset} to {MaxOffset}.";
            return false;
        }
        return true;
    }

    /// <summary>Reads <c>?yaw=</c> (-360 to 360) and <c>?pitch=</c> (-90 to 90) camera angles in degrees; both optional.</summary>
    private bool TryGetView(out Tiny3DRenderer.View view, out string error)
    {
        view = default; error = "";
        if (!TryGetAngle("yaw", -360, 360, out var yaw, out error) || !TryGetAngle("pitch", -90, 90, out var pitch, out error))
            return false;
        view = new Tiny3DRenderer.View(yaw, pitch);
        return true;
    }

    private bool TryGetAngle(string name, double min, double max, out double? value, out string error)
    {
        value = null; error = "";
        var raw = Request.Query[name].FirstOrDefault();
        if (string.IsNullOrEmpty(raw))
            return true;

        if (!double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)
            || double.IsNaN(d) || double.IsInfinity(d) || d < min || d > max)
        {
            error = $"Invalid {name}. Use a number of degrees from {min} to {max}.";
            return false;
        }
        value = d;
        return true;
    }

    private static bool? ParseFlag(string? raw) => string.IsNullOrEmpty(raw) ? null
        : raw.ToLowerInvariant() switch { "0" or "false" or "off" or "no" or "none" => false, _ => true };

    /// <summary>
    /// Reads layer toggles <c>?hat= ?jacket= ?sleeves= ?pants=</c> (plus <c>lsleeve rsleeve lpants rpants</c>; 0/false/off hides)
    /// and <c>?aa=</c> / <c>?antialias=</c> (off or 0 disables, 1 to 4 sets the supersampling level, default 3).
    /// </summary>
    private bool TryGetOptions(out Tiny3DRenderer.Options options, out string error)
    {
        error = "";
        bool Flag(string name, bool fallback) => ParseFlag(Request.Query[name].FirstOrDefault()) ?? fallback;
        var sleeves = Flag("sleeves", true);
        var pants = Flag("pants", true);

        var aa = 3;
        var raw = Request.Query["aa"].FirstOrDefault() ?? Request.Query["antialias"].FirstOrDefault();
        if (!string.IsNullOrEmpty(raw))
        {
            var lower = raw.ToLowerInvariant();
            if (lower is "off" or "false" or "no" or "none" or "0") aa = 1;
            else if (lower is "on" or "true" or "yes") aa = 3;
            else if (!int.TryParse(raw, out aa) || aa < 1 || aa > 4)
            {
                error = "Invalid aa. Use off, on, or a level from 1 to 4.";
                options = default;
                return false;
            }
        }

        options = new Tiny3DRenderer.Options(
            Hat: Flag("hat", true), Jacket: Flag("jacket", true),
            LeftSleeve: Flag("lsleeve", sleeves), RightSleeve: Flag("rsleeve", sleeves),
            LeftPants: Flag("lpants", pants), RightPants: Flag("rpants", pants),
            Antialias: aa);
        return true;
    }

    /// <summary><c>?view=back</c> renders the back of the player; <c>front</c> (default) the front.</summary>
    private bool WantsBack() => string.Equals(Request.Query["view"].FirstOrDefault(), "back", StringComparison.OrdinalIgnoreCase);

    /// <summary><c>?mirror=left</c> flips the render horizontally; <c>right</c> (default) leaves it as is.</summary>
    private bool WantsMirror() => string.Equals(Request.Query["mirror"].FirstOrDefault(), "left", StringComparison.OrdinalIgnoreCase);

    private string? ValidateViewParams()
    {
        var view = Request.Query["view"].FirstOrDefault();
        if (!string.IsNullOrEmpty(view) && !view.Equals("front", StringComparison.OrdinalIgnoreCase) && !view.Equals("back", StringComparison.OrdinalIgnoreCase))
            return "Invalid view. Use front or back.";
        var mirror = Request.Query["mirror"].FirstOrDefault();
        if (!string.IsNullOrEmpty(mirror) && !mirror.Equals("left", StringComparison.OrdinalIgnoreCase) && !mirror.Equals("right", StringComparison.OrdinalIgnoreCase))
            return "Invalid mirror. Use left or right.";
        return null;
    }

    private async Task<IActionResult> RenderFlat(string username, int size, string? model,
        Func<Image<Rgba32>, int, bool, Image<Rgba32>> render)
    {
        if (ValidateViewParams() is { } err) return BadRequest(err);
        return await RenderSkin(username, size, model, (img, s, slim) =>
        {
            var result = render(img, s, slim);
            if (WantsMirror()) result.Mutate(c => c.Flip(FlipMode.Horizontal));
            return result;
        });
    }

    private async Task<IActionResult> RenderStyled(string username, int size, string? model,
        Func<Image<Rgba32>, int, bool, Tiny3DRenderer.Options, Image<Rgba32>> render)
    {
        if (!TryGetOptions(out var options, out var optError)) return BadRequest(optError);
        return await RenderFlat(username, size, model, (img, s, slim) => render(img, s, slim, options));
    }

    private const string UsernamePattern = @"^[\p{L}0-9\-_.!$%^&*()\[\]:;]+$";

    public AvatarController(ISkinService skinService, IImageProcessingService imageProcessingService, RenderCache renderCache)
    {
        _renderCache = renderCache;
        _skinService = skinService;
        _imageProcessingService = imageProcessingService;
    }

    [HttpGet("avatar/{username}")]
    public async Task<IActionResult> GetAvatar(string username, [FromQuery] int size = 64)
    {
        return await GetAvatarInternal(username, size);
    }

    [HttpGet("avatar/{username}/{size}")]
    [HttpGet("avatar/{username}/{size}.png")]
    [HttpGet("{username}/{size}")]
    [HttpGet("{username}/{size}.png")]
    public async Task<IActionResult> GetAvatarRoute(string username, int size)
    {
        return await GetAvatarInternal(username, size);
    }

    private async Task<IActionResult> GetAvatarInternal(string username, int size)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        if (size < 8 || size > 512)
            return BadRequest("Size must be between 8 and 512.");

        if (!TryGetFrame(out var scale, out var dx, out var dy, out var frameError))
            return BadRequest(frameError);

        if (TryCached(username) is { } hit)
            return hit;

        var skinBytes = await ResolveSkinBytesAsync(username);
        if (skinBytes == null)
            return NotFound(NotFoundIfUnknown ? "Player not found." : "Could not retrieve a default skin.");

        using var skinImage = Image.Load<Rgba32>(skinBytes);
        using var avatar = _imageProcessingService.GetAvatar(skinImage, size);

        using var framed = Frame(avatar, avatar.Width, avatar.Height, scale, dx, dy, smooth: false);
        return await PngResult(framed, username);
    }

    [HttpGet("body/{username}")]
    public async Task<IActionResult> GetBodyFront(string username, [FromQuery] int size = 100, [FromQuery] string? model = null)
    {
        return await RenderFlat(username, size, model, (img, s, isSlim) => WantsBack() ? _imageProcessingService.GetSkinBack(img, s, isSlim) : _imageProcessingService.GetSkinFront(img, s, isSlim));
    }

    [HttpGet("body/{username}/{size}")]
    [HttpGet("body/{username}/{size}.png")]
    public async Task<IActionResult> GetBodyFrontRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderFlat(username, size, model, (img, s, isSlim) => WantsBack() ? _imageProcessingService.GetSkinBack(img, s, isSlim) : _imageProcessingService.GetSkinFront(img, s, isSlim));
    }

    [HttpGet("body/back/{username}")]
    public async Task<IActionResult> GetBodyBack(string username, [FromQuery] int size = 100, [FromQuery] string? model = null)
    {
        return await RenderFlat(username, size, model, (img, s, isSlim) => _imageProcessingService.GetSkinBack(img, s, isSlim));
    }

    [HttpGet("body/back/{username}/{size}")]
    [HttpGet("body/back/{username}/{size}.png")]
    public async Task<IActionResult> GetBodyBackRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderFlat(username, size, model, (img, s, isSlim) => _imageProcessingService.GetSkinBack(img, s, isSlim));
    }

    [HttpGet("skin/{username}")]
    public async Task<IActionResult> GetSkin(string username)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        var context = await _skinService.GetSkinContextAsync(username, Priority, HttpContext.RequestAborted);
        if (context == null && NotFoundIfUnknown)
            return NotFound("Player not found.");

        var skinBytes = context?.SkinBytes ?? await _skinService.GetDefaultSkinAsync(HttpContext.RequestAborted);
        if (skinBytes == null)
            return NotFound("Could not retrieve a default skin.");

        // Lets clients such as the 3D viewer pick the right arm width instead of guessing from pixels.
        Response.Headers.CacheControl = "public, max-age=300";
        Response.Headers["X-Skin-Model"] = context?.IsSlim == true ? "slim" : "classic";
        return File(skinBytes, "image/png");
    }

    [HttpGet("download/{username}")]
    public async Task<IActionResult> DownloadSkin(string username)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        var skinBytes = await ResolveSkinBytesAsync(username);
        if (skinBytes == null)
            return NotFound("Could not retrieve a default skin.");

        return File(skinBytes, "image/png", $"{username}.png");
    }

    [HttpGet("3dpfp/{username}")]
    public async Task<IActionResult> Get3DAvatar(string username, [FromQuery] int size = 256, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.Get3DAvatar(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("3dpfp/{username}/{size}")]
    [HttpGet("3dpfp/{username}/{size}.png")]
    public async Task<IActionResult> Get3DAvatarRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.Get3DAvatar(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("isohead/{username}")]
    public async Task<IActionResult> GetIsometricHead(string username, [FromQuery] int size = 256, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.GetIsometricHead(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("isohead/{username}/{size}")]
    [HttpGet("isohead/{username}/{size}.png")]
    public async Task<IActionResult> GetIsometricHeadRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.GetIsometricHead(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("isobust/{username}")]
    public async Task<IActionResult> GetIsometricBust(string username, [FromQuery] int size = 256, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.GetIsometricBust(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("isobust/{username}/{size}")]
    [HttpGet("isobust/{username}/{size}.png")]
    public async Task<IActionResult> GetIsometricBustRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.GetIsometricBust(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("isobody/{username}")]
    public async Task<IActionResult> GetIsometricBody(string username, [FromQuery] int size = 256, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.GetIsometricBody(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("isobody/{username}/{size}")]
    [HttpGet("isobody/{username}/{size}.png")]
    public async Task<IActionResult> GetIsometricBodyRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim, view, o) => _imageProcessingService.GetIsometricBody(img, s, isSlim, view, o), smooth: true, angled: true);
    }

    [HttpGet("mini/{username}")]
    public Task<IActionResult> GetMini(string username, [FromQuery] int size = 128, [FromQuery] string? model = null) =>
        RenderStyled(username, size, model, (img, s, slim, o) => StyledAvatars.Mini(img, s, slim, o, WantsBack()));

    [HttpGet("mini/{username}/{size}")]
    [HttpGet("mini/{username}/{size}.png")]
    public Task<IActionResult> GetMiniRoute(string username, int size, [FromQuery] string? model = null) =>
        RenderStyled(username, size, model, (img, s, slim, o) => StyledAvatars.Mini(img, s, slim, o, WantsBack()));

    [HttpGet("drops/{username}")]
    public Task<IActionResult> GetDrops(string username, [FromQuery] int size = 128, [FromQuery] string? model = null) =>
        RenderStyled(username, size, model, (img, s, slim, o) => StyledAvatars.Drops(img, s, slim, o));

    [HttpGet("drops/{username}/{size}")]
    [HttpGet("drops/{username}/{size}.png")]
    public Task<IActionResult> GetDropsRoute(string username, int size, [FromQuery] string? model = null) =>
        RenderStyled(username, size, model, (img, s, slim, o) => StyledAvatars.Drops(img, s, slim, o));

    [HttpGet("pfp/{username}")]
    public async Task<IActionResult> GetPfp(string username, [FromQuery] int size = 128)
    {
        return await RenderSkin(username, size, null, (img, s, _) => _imageProcessingService.GetPfp(img, s));
    }

    [HttpGet("pfp/{username}/{size}")]
    [HttpGet("pfp/{username}/{size}.png")]
    public async Task<IActionResult> GetPfpRoute(string username, int size)
    {
        return await RenderSkin(username, size, null, (img, s, _) => _imageProcessingService.GetPfp(img, s));
    }

    [HttpGet("bust/{username}")]
    public async Task<IActionResult> GetBust(string username, [FromQuery] int size = 100, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetBust(img, s, isSlim));
    }

    [HttpGet("bust/{username}/{size}")]
    [HttpGet("bust/{username}/{size}.png")]
    public async Task<IActionResult> GetBustRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetBust(img, s, isSlim));
    }

    private Task<IActionResult> RenderSkin(string username, int size, string? model, Func<Image<Rgba32>, int, bool, Image<Rgba32>> renderFunc, bool smooth = false) =>
        RenderSkin(username, size, model, (img, s, slim, _, _) => renderFunc(img, s, slim), smooth, angled: false);

    private async Task<IActionResult> RenderSkin(string username, int size, string? model, Func<Image<Rgba32>, int, bool, Tiny3DRenderer.View, Tiny3DRenderer.Options, Image<Rgba32>> renderFunc, bool smooth, bool angled)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        if (size < 8 || size > 512)
            return BadRequest("Size must be between 8 and 512.");

        if (!TryGetFrame(out var scale, out var dx, out var dy, out var frameError))
            return BadRequest(frameError);

        var view = default(Tiny3DRenderer.View);
        if (angled && !TryGetView(out view, out var viewError))
            return BadRequest(viewError);

        var options = new Tiny3DRenderer.Options();
        if (angled && !TryGetOptions(out options, out var optError))
            return BadRequest(optError);

        if (TryCached(username) is { } hit)
            return hit;

        var context = await _skinService.GetSkinContextAsync(username, Priority, HttpContext.RequestAborted);
        if (context == null && NotFoundIfUnknown)
            return NotFound("Player not found.");

        var skinBytes = context?.SkinBytes ?? await _skinService.GetDefaultSkinAsync(HttpContext.RequestAborted);

        if (skinBytes == null)
            return NotFound("Could not retrieve a default skin.");

        using var skinImage = Image.Load<Rgba32>(skinBytes);

        // ?model=slim|classic wins, then the source's metadata, then the texture itself.
        var isSlim = SkinModelDetector.ParseOverride(model)
                     ?? ((context?.IsSlim ?? false) || SkinModelDetector.LooksSlim(skinImage));

        // The 3D render is smooth, so zooming in re-renders bigger instead of stretching a small image.
        var renderSize = smooth && scale > 1 ? (int)Math.Min(2048, Math.Ceiling(size * scale)) : size;
        using var resultImage = renderFunc(skinImage, renderSize, isSlim, view, options);

        // Flat renders keep their own canvas; the 3D render's canvas is the requested size (minimum 64).
        var canvas = smooth ? Math.Max(size, 64) : 0;
        using var framed = Frame(resultImage, smooth ? canvas : resultImage.Width, smooth ? canvas : resultImage.Height, scale, dx, dy, smooth);

        return await PngResult(framed, username);
    }

    /// <summary>Resolves the player's skin, falling back to the default skin when no source knows the name.</summary>
    private async Task<byte[]?> ResolveSkinBytesAsync(string username)
    {
        var skin = await _skinService.GetSkinAsync(username, Priority, HttpContext.RequestAborted);
        if (skin == null && NotFoundIfUnknown)
            return null;

        return skin ?? await _skinService.GetDefaultSkinAsync(HttpContext.RequestAborted);
    }

    internal static bool IsValidUsername(string username)
    {
        return !string.IsNullOrWhiteSpace(username)
               && System.Text.RegularExpressions.Regex.IsMatch(username, UsernamePattern);
    }

    /// <summary>Applies scale and offset, or returns a copy untouched when there is nothing to do.</summary>
    private Image<Rgba32> Frame(Image<Rgba32> image, int canvasW, int canvasH, float scale, int dx, int dy, bool smooth)
    {
        if (scale == 1f && dx == 0 && dy == 0 && image.Width == canvasW && image.Height == canvasH)
            return image.Clone();

        return _imageProcessingService.Reframe(image, canvasW, canvasH, scale, dx, dy, smooth);
    }

    /// <summary>Cache key for the current request: path and query, case-insensitive (usernames are).</summary>
    private string CacheKey => $"{Request.Path}{Request.QueryString}".ToLowerInvariant();

    /// <summary>Serves a previously rendered image for this exact URL, or null on a miss.</summary>
    private IActionResult? TryCached(string username) =>
        _renderCache.TryGet(CacheKey, out var image) && image != null ? ImageResult(image, username) : null;

    private async Task<IActionResult> PngResult(Image<Rgba32> image, string username)
    {
        using var ms = new MemoryStream();
        await image.SaveAsPngAsync(ms);

        var rendered = _renderCache.Add(CacheKey, ms.ToArray());
        return ImageResult(rendered, username);
    }

    /// <summary>Sends the PNG with an ETag; the framework answers a matching If-None-Match with 304.</summary>
    private IActionResult ImageResult(RenderedImage image, string username)
    {
        Response.Headers.CacheControl = "public, max-age=300";
        var imageUrl = $"{Request.Scheme}://{Request.Host}/avatar/{Uri.EscapeDataString(username)}?size=64";
        Response.Headers["Link"] = $"<{imageUrl}>; rel=\"icon\"; type=\"image/png\"";

        return File(image.Png, "image/png", lastModified: null, entityTag: new EntityTagHeaderValue(image.ETag));
    }
}
