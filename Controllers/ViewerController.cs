using Microsoft.AspNetCore.Mvc;

namespace MegaSkins.Controllers;

/// <summary>Serves the interactive, embeddable 3D skin viewer.</summary>
[ApiController]
[Route("")]
public class ViewerController : ControllerBase
{
    /// <remarks>
    /// Query options: <c>animation</c> (walk, run, idle, wave, fly, crouch, none),
    /// <c>rotate</c> (false stops auto-rotation), <c>bg</c> (transparent or an RRGGBB hex colour), <c>priority</c> (skin source order, e.g. 213).
    /// </remarks>
    [HttpGet("3d/{username}")]
    public IActionResult Get3DViewer(string username)
    {
        if (!AvatarController.IsValidUsername(username))
            return BadRequest("Invalid username.");

        // The page reads the username from its own URL, so nothing user-supplied is written into the HTML.
        return Content(ViewerHtml, "text/html");
    }

    private const string ViewerHtml = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="UTF-8">
            <meta name="viewport" content="width=device-width, initial-scale=1.0">
            <title>MegaSkins 3D Viewer</title>
            <link rel="icon" id="favicon" type="image/png" href="/favicon.ico">
            <style>
                html, body { margin: 0; height: 100%; overflow: hidden; background: #0f172a; }
                canvas { display: block; cursor: grab; touch-action: none; }
                canvas:active { cursor: grabbing; }
                #status {
                    position: fixed; inset: 0; display: grid; place-items: center;
                    color: #94a3b8; font: 500 0.9rem system-ui, sans-serif; pointer-events: none;
                }
            </style>
        </head>
        <body>
            <canvas id="viewer" aria-label="3D skin viewer. Drag to rotate, scroll to zoom."></canvas>
            <div id="status" role="status">Loading skin…</div>
            <script src="https://cdn.jsdelivr.net/npm/skinview3d@3.4.2/bundles/skinview3d.bundle.js"></script>
            <script>
            (async () => {
                const status = document.getElementById("status");
                const params = new URLSearchParams(location.search);

                // /3d/{username}: take the name from our own URL instead of having the server template it in.
                let username = location.pathname.split("/").filter(Boolean)[1] || "";
                try { username = decodeURIComponent(username); } catch { /* keep it raw */ }
                const encoded = encodeURIComponent(username);

                document.title = `${username} · MegaSkins 3D`;
                document.getElementById("favicon").href = `/avatar/${encoded}?size=64`;

                // ?bg=transparent for embedding, ?bg=RRGGBB for a solid colour.
                const bg = params.get("bg") || "";
                if (bg === "transparent") {
                    document.documentElement.style.background = document.body.style.background = "transparent";
                } else if (/^[0-9a-f]{6}$/i.test(bg)) {
                    document.documentElement.style.background = document.body.style.background = `#${bg}`;
                }

                if (typeof skinview3d === "undefined") {
                    status.textContent = "Couldn't load the 3D viewer.";
                    return;
                }

                let viewer;
                try {
                    viewer = new skinview3d.SkinViewer({
                        canvas: document.getElementById("viewer"),
                        width: innerWidth,
                        height: innerHeight,
                    });
                } catch {
                    status.textContent = "The 3D view needs WebGL, which isn't available here.";
                    return;
                }

                viewer.zoom = 0.8; // leaves headroom for the walk cycle's bob
                viewer.autoRotate = params.get("rotate") !== "false";
                viewer.autoRotateSpeed = 0.6;

                const animations = {
                    walk: skinview3d.WalkingAnimation,
                    run: skinview3d.RunningAnimation,
                    idle: skinview3d.IdleAnimation,
                    wave: skinview3d.WaveAnimation,
                    fly: skinview3d.FlyingAnimation,
                    crouch: skinview3d.CrouchAnimation,
                };
                const Animation = animations[params.get("animation") || "walk"];
                viewer.animation = Animation ? new Animation() : null; // ?animation=none holds a still pose

                addEventListener("resize", () => viewer.setSize(innerWidth, innerHeight));

                try {
                    const priority = params.get("priority");
                    const res = await fetch(`/skin/${encoded}` + (priority ? `?priority=${encodeURIComponent(priority)}` : ""));
                    if (!res.ok) throw new Error(`HTTP ${res.status}`);
                    // /skin reports the arm model, so slim skins don't get classic 4px arms.
                    const model = res.headers.get("X-Skin-Model") === "slim" ? "slim" : "default";
                    const url = URL.createObjectURL(await res.blob());
                    await viewer.loadSkin(url, { model });
                    URL.revokeObjectURL(url);
                    status.remove();
                } catch {
                    status.textContent = "Skin not found";
                }
            })();
            </script>
        </body>
        </html>
        """;
}
