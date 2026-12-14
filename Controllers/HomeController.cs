using Microsoft.AspNetCore.Mvc;
using System.Reflection;

namespace MegaSkins.Controllers;

[ApiController]
[Route("")]
public class HomeController : ControllerBase
{
    [HttpGet]
    public IActionResult Index()
    {
        var version = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "0.0.0";
        
        if (version.Contains('+')) version = version.Split('+')[0];

        var html = @"
<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>MegaSkins Beyond! - Minecraft Skin API</title>
    <link rel=""icon"" href=""https://minotar.net/avatar/MegalodonOwO"" type=""image/png"">
    <link rel=""preconnect"" href=""https://fonts.googleapis.com"">
    <link rel=""preconnect"" href=""https://fonts.gstatic.com"" crossorigin>
    <link href=""https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500&display=swap"" rel=""stylesheet"">
    <style>
        :root {
            --bg-color: #0f172a;
            --card-bg: #1e293b;
            --text-primary: #f8fafc;
            --text-secondary: #94a3b8;
            --accent: #10b981;
            --accent-hover: #059669;
            --code-bg: #020617;
            --border: #334155;
        }

        * { box-sizing: border-box; }

        body {
            font-family: 'Inter', system-ui, sans-serif;
            background-color: var(--bg-color);
            color: var(--text-primary);
            margin: 0;
            padding: 0;
            line-height: 1.6;
        }

        .container {
            max-width: 1100px;
            margin: 0 auto;
            padding: 2rem;
        }

        header {
            text-align: center;
            margin-bottom: 3rem;
            padding: 2rem 0 2rem;
            border-bottom: 1px solid var(--border);
        }

        h1 {
            font-size: 3.5rem;
            font-weight: 800;
            margin: 0;
            background: linear-gradient(to right, #34d399, #3b82f6);
            -webkit-background-clip: text;
            -webkit-text-fill-color: transparent;
            letter-spacing: -0.05em;
        }

        .subtitle {
            color: var(--text-secondary);
            font-size: 1.25rem;
            margin-top: 1rem;
        }

        .badges {
            display: flex;
            justify-content: center;
            align-items: center;
            gap: 0.75rem;
            margin-top: 1rem;
        }

        .version-badge {
            background: rgba(16, 185, 129, 0.1);
            color: var(--accent);
            padding: 0.25rem 0.75rem;
            border-radius: 9999px;
            font-size: 0.875rem;
            font-weight: 600;
            border: 1px solid rgba(16, 185, 129, 0.2);
        }

        .github-btn {
            display: flex;
            align-items: center;
            gap: 0.5rem;
            background: rgba(255, 255, 255, 0.1);
            color: var(--text-primary);
            padding: 0.25rem 0.75rem;
            border-radius: 9999px;
            font-size: 0.875rem;
            font-weight: 600;
            border: 1px solid var(--border);
            transition: all 0.2s;
            text-decoration: none;
        }
        .github-btn:hover {
            background: rgba(255, 255, 255, 0.2);
            text-decoration: none;
        }

        /* Tabs */
        .tabs {
            display: flex;
            justify-content: center;
            gap: 1rem;
            margin-bottom: 3rem;
        }

        .tab-btn {
            background: transparent;
            border: none;
            color: var(--text-secondary);
            font-size: 1rem;
            font-weight: 600;
            padding: 0.75rem 1.5rem;
            cursor: pointer;
            border-radius: 9999px;
            transition: all 0.2s;
        }

        .tab-btn:hover {
            color: var(--text-primary);
            background: rgba(255,255,255,0.05);
        }

        .tab-btn.active {
            color: var(--bg-color);
            background: var(--accent);
        }

        .tab-content {
            display: none;
            animation: fadeIn 0.3s ease;
        }

        .tab-content.active {
            display: block;
        }

        @keyframes fadeIn {
            from { opacity: 0; transform: translateY(10px); }
            to { opacity: 1; transform: translateY(0); }
        }

        /* Documentation Cards */
        .endpoint-card {
            background: var(--card-bg);
            border-radius: 16px;
            padding: 2rem;
            margin-bottom: 2rem;
            border: 1px solid var(--border);
        }

        .endpoint-section {
            display: grid;
            grid-template-columns: 1fr 200px;
            gap: 2rem;
            align-items: center;
        }

        .endpoint-info h2 {
            margin-top: 0;
            color: var(--accent);
            font-size: 1.5rem;
        }

        .endpoint-desc {
            color: var(--text-secondary);
            margin-bottom: 1.5rem;
        }

        .divider {
            border: 0;
            height: 1px;
            background: var(--border);
            margin: 2rem 0;
        }

        .code-block {
            background: var(--code-bg);
            padding: 1rem;
            border-radius: 8px;
            font-family: 'JetBrains Mono', monospace;
            font-size: 0.9rem;
            color: #e2e8f0;
            border: 1px solid var(--border);
            overflow-x: auto;
        }

        .code-line {
            display: block;
            margin-bottom: 0.5rem;
        }
        .code-line:last-child { margin-bottom: 0; }
        .method { color: #a78bfa; font-weight: bold; margin-right: 0.5rem; }
        .url { color: #93c5fd; }

        .preview-image {
            width: 180px;
            height: 180px;
            background: rgba(0,0,0,0.2);
            border-radius: 12px;
            padding: 10px;
            /* Previews are requested at 2x their 160px content box, so they are shrunk by exactly half
               (or shown 1:1 on high-DPI screens). Smooth scaling keeps that sharp; pixelated would
               make the smooth 3D renders jagged. Flat pixel art is switched to pixelated by script
               only when it is enlarged. */
            image-rendering: auto;
            object-fit: contain;
            border: 1px solid var(--border);
        }
        /* The raw skin is a fixed 64px texture: show it at exactly 2x with hard pixel edges. */
        .preview-image.skin-texture {
            padding: 26px;
            image-rendering: pixelated;
        }

        /* Playground */
        .playground-container {
            background: var(--card-bg);
            border-radius: 16px;
            padding: 2rem;
            border: 1px solid var(--border);
        }

        .controls {
            display: grid;
            grid-template-columns: repeat(5, minmax(0, 1fr));
            gap: 1.5rem;
            margin-bottom: 2rem;
        }

        @media (max-width: 900px) {
            .controls { grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); }
        }

        .control-group {
            display: flex;
            flex-direction: column;
            gap: 0.5rem;
        }

        label {
            font-size: 0.875rem;
            font-weight: 600;
            color: var(--text-secondary);
        }

        input, select {
            background: var(--bg-color);
            border: 1px solid var(--border);
            color: var(--text-primary);
            padding: 0.75rem;
            border-radius: 8px;
            font-family: inherit;
            font-size: 1rem;
        }

        input:focus, select:focus {
            outline: none;
            border-color: var(--accent);
        }

        .pg-result {
            background: var(--bg-color);
            border-radius: 12px;
            padding: 2rem;
            display: flex;
            flex-direction: column;
            align-items: center;
            gap: 1.5rem;
            border: 1px solid var(--border);
        }

        .pg-url-display {
            background: var(--code-bg);
            padding: 1rem;
            border-radius: 8px;
            font-family: 'JetBrains Mono', monospace;
            color: var(--accent);
            word-break: break-all;
            text-align: center;
            cursor: pointer;
        }
        
        .pg-url-display:hover {
            opacity: 0.8;
        }

        footer {
            text-align: center;
            margin-top: 4rem;
            color: var(--text-secondary);
            font-size: 0.9rem;
        }

        .preview-3d {
            width: 180px;
            height: 240px;
            border: 1px solid var(--border);
            border-radius: 12px;
            background: rgba(0,0,0,0.2);
        }

        .pg-3d {
            width: 100%;
            max-width: 360px;
            height: 420px;
        }

        /* Wrapper that stays out of the flex layout, so the 2D preview and 3D viewer can be swapped */
        .pg-2d { display: contents; }
        .pg-2d[hidden] { display: none; }

        .params {
            width: 100%;
            border-collapse: collapse;
            font-size: 0.9rem;
        }
        .params th, .params td {
            text-align: left;
            vertical-align: top;
            padding: 0.75rem;
            border-bottom: 1px solid var(--border);
        }
        .params th { color: var(--text-secondary); font-weight: 600; }
        .params code, .endpoint-desc code {
            font-family: 'JetBrains Mono', monospace;
            background: var(--code-bg);
            padding: 0.1rem 0.35rem;
            border-radius: 4px;
            color: #e2e8f0;
        }

        a { color: var(--accent); text-decoration: none; }
        a:hover { text-decoration: underline; }

        @media (max-width: 768px) {
            .endpoint-section { grid-template-columns: 1fr; }
            .preview-image, .preview-3d { margin: 0 auto; }
            h1 { font-size: 2.5rem; }
        }
    </style>
</head>
<body>
    <div class=""container"">
        <header>
            <h1>MegaSkins Beyond!</h1>
            <div class=""badges"">
                <div class=""version-badge"">v{{VERSION}}</div>
                <a href=""https://github.com/sepkko/MegaSkinsBeyond"" target=""_blank"" rel=""noopener"" class=""github-btn"">
                    <svg height=""16"" width=""16"" viewBox=""0 0 16 16"" fill=""currentColor"">
                        <path d=""M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27.68 0 1.36.09 2 .27 1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.013 8.013 0 0016 8c0-4.42-3.58-8-8-8z""></path>
                    </svg>
                    GitHub
                </a>
            </div>
            <div class=""subtitle"">High-performance skin avatar API for Mojang, Ely.by, TLauncher &amp; SKMedix</div>
        </header>

        <nav class=""tabs"">
            <button class=""tab-btn active"" onclick=""switchTab('docs')"">Documentation</button>
            <button class=""tab-btn"" onclick=""switchTab('playground')"">Playground</button>
        </nav>

        <main id=""docs"" class=""tab-content active"">
            <div class=""endpoint-card"" style=""display: block;"">
                <!-- Avatar -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Avatar</h2>
                        <p class=""endpoint-desc"">The standard face view of the player. Perfect for chat heads, tab lists, and comments.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/avatar/{username}?size={pixels}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/{username}/{size}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/avatar/MegalodonUwU?size=320"" alt=""Avatar Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <!-- Bust -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Bust</h2>
                        <p class=""endpoint-desc"">A head and shoulders view. Great for profile pages and user cards.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/bust/{username}?size={pixels}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/bust/{username}/{size}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/bust/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/bust/MegalodonUwU?size=320"" alt=""Bust Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <!-- Body -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Body</h2>
                        <p class=""endpoint-desc"">The full body, front by default. Add <code>?view=back</code> for the back, and <code>?mirror=left</code> to flip it.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/body/{username}?size={pixels}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/body/{username}/{size}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/body/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/body/MegalodonUwU?size=320"" alt=""Body Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <!-- Isometric Head -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Isometric Head</h2>
                        <p class=""endpoint-desc"">The player's head as an isometric cube on a transparent background. Rotate it with <code>yaw</code> and <code>pitch</code>. Defaults to 256px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/isohead/{username}?size={pixels}&amp;yaw=-45&amp;pitch=35</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/isohead/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/isohead/MegalodonUwU?size=320"" alt=""Isometric Head Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Isometric Bust</h2>
                        <p class=""endpoint-desc"">Head and shoulders with true proportions on a transparent background. Hide second layers with <code>hat</code>, <code>jacket</code>, <code>sleeves</code>, and turn antialiasing off with <code>aa=off</code>. Defaults to 256px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/isobust/{username}?size={pixels}&amp;hat=0&amp;aa=off</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/isobust/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/isobust/MegalodonUwU?size=320"" alt=""Isometric Bust Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Isometric Body</h2>
                        <p class=""endpoint-desc"">The full standing body as an isometric render. Also takes <code>pants</code>, <code>lsleeve</code>, <code>rsleeve</code>, <code>lpants</code>, <code>rpants</code> and <code>aa</code>. Defaults to 256px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/isobody/{username}?size={pixels}&amp;jacket=0&amp;pants=0</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/isobody/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/isobody/MegalodonUwU?size=320"" alt=""Isometric Body Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Mini (Chibi)</h2>
                        <p class=""endpoint-desc"">A big-head chibi: full-size head on a half-size body, in flat pixel art. Takes the layer toggles, <code>?view=back</code> for the back and <code>?mirror=left</code> to flip it. Defaults to 128px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/mini/{username}?size={pixels}&amp;hat=0</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/mini/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/mini/MegalodonUwU?size=320"" alt=""Mini (Chibi) Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Drops</h2>
                        <p class=""endpoint-desc"">An oversized head turned to show its side, with a squashed body and limbs peeking out below, in the Mojang drops style. Takes the layer toggles, <code>?view=back</code> for the back and <code>?mirror=left</code> to flip it. Defaults to 128px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/drops/{username}?size={pixels}&amp;jacket=0</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/drops/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/drops/MegalodonUwU?size=320"" alt=""Drops Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <!-- Profile Picture -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Profile Picture</h2>
                        <p class=""endpoint-desc"">A stylized pixel-art bust (head and shoulders) with light shading, on a transparent background. Defaults to 128px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/pfp/{username}?size={pixels}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/pfp/{username}/{size}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/pfp/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/pfp/MegalodonUwU?size=320"" alt=""Profile Picture Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <!-- 3D Profile Picture -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>3D Profile Picture</h2>
                        <p class=""endpoint-desc"">A big-head 3D render of the player on a transparent background, from a fixed camera angle. Made for profile pictures and Discord-style avatars. Defaults to 256px.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/3dpfp/{username}?size={pixels}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/3dpfp/{username}/{size}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/3dpfp/{username}/{size}.png</span></span>
                        </div>
                    </div>
                    <img src=""/3dpfp/MegalodonUwU?size=320"" alt=""3D Profile Picture Preview"" class=""preview-image"">
                </div>

                <hr class=""divider"">

                <!-- 3D Viewer -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>3D Viewer</h2>
                        <p class=""endpoint-desc"">An interactive 3D model of the player. Drag to rotate, scroll to zoom. Drop it into any page with an iframe.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/3d/{username}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/3d/{username}?animation=run&amp;rotate=false&amp;bg=transparent</span></span>
                        </div>
                        <p class=""endpoint-desc"" style=""margin: 1rem 0 0; font-size: 0.875rem;""><code>animation</code>: walk (default), run, idle, wave, fly, crouch, none. <code>bg</code>: transparent or an RRGGBB hex colour.</p>
                    </div>
                    <iframe src=""/3d/MegalodonUwU?bg=transparent"" title=""3D Viewer Preview"" class=""preview-3d"" loading=""lazy""></iframe>
                </div>

                <hr class=""divider"">

                <!-- Raw Skin -->
                <div class=""endpoint-section"">
                    <div class=""endpoint-info"">
                        <h2>Raw Skin</h2>
                        <p class=""endpoint-desc"">The original skin texture file. Useful for skin editors or custom rendering. The <code>X-Skin-Model</code> response header says whether it's a <code>slim</code> or <code>classic</code> model.</p>
                        <div class=""code-block"">
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/skin/{username}</span></span>
                            <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/download/{username}</span></span>
                        </div>
                    </div>
                    <img src=""/skin/MegalodonUwU"" alt=""Raw Skin Preview"" class=""preview-image skin-texture"">
                </div>
            </div>

            <div class=""endpoint-card"" style=""display: block;"">
                <div class=""endpoint-info"">
                    <h2>URL Parameters</h2>
                    <p class=""endpoint-desc"">Add these to the query string of any endpoint. Parameters that an endpoint doesn't use are ignored. Responses carry an <code>ETag</code> and are rate limited to 120 requests per minute per IP (HTTP 429); <code>/health</code> is a health check.</p>
                    <table class=""params"">
                        <thead><tr><th>Parameter</th><th>Values</th><th>Applies to</th></tr></thead>
                        <tbody>
                            <tr><td><code>size</code></td><td>8 to 512 pixels. Defaults: 64 avatar, 100 bust and body, 128 pfp, 256 3dpfp.</td><td>Avatar, bust, body, pfp, 3dpfp</td></tr>
                            <tr><td><code>scale</code></td><td>Zoom the character inside the image, from <code>0.1</code> to <code>4</code> (default <code>1</code>). The image keeps its size: below 1 shrinks the character, above 1 zooms in and crops the edges. The background stays transparent.</td><td>Avatar, bust, body, pfp, 3dpfp</td></tr>
                            <tr><td><code>x</code>, <code>y</code></td><td>Move the character by whole pixels, <code>-2048</code> to <code>2048</code> (default <code>0</code>). Positive <code>x</code> moves right, positive <code>y</code> moves down. Applied after <code>scale</code>.</td><td>Avatar, bust, body, pfp, 3dpfp</td></tr>
                            <tr><td><code>model</code></td><td><code>slim</code> or <code>classic</code>. Forces the arm model; by default it comes from the skin source, then from the texture.</td><td>Bust, body, 3dpfp</td></tr>
                            <tr><td><code>view</code></td><td><code>front</code> (default) or <code>back</code>. Anything else returns 400.</td><td>Body, mini, drops</td></tr>
                            <tr><td><code>mirror</code></td><td><code>left</code> flips the image horizontally; <code>right</code> (default) leaves it as is. Anything else returns 400.</td><td>Body, mini, drops</td></tr>
                            <tr><td><code>yaw</code>, <code>pitch</code></td><td>Rotate the camera in degrees. <code>yaw</code> -360 to 360 turns around the player, <code>pitch</code> -90 to 90 looks down (positive) or up. Defaults: -38 / 33 for 3dpfp, -45 / 35.264 for the isometric renders.</td><td>3dpfp, isohead, isobust, isobody</td></tr>
                            <tr><td><code>hat</code>, <code>jacket</code>, <code>sleeves</code>, <code>pants</code></td><td>Second-layer toggles. <code>0</code>, <code>false</code> or <code>off</code> hides that overlay. Single limbs: <code>lsleeve</code>, <code>rsleeve</code>, <code>lpants</code>, <code>rpants</code>.</td><td>3dpfp, isohead, isobust, isobody, mini, drops</td></tr>
                            <tr><td><code>aa</code> / <code>antialias</code></td><td><code>off</code> (or <code>0</code>) disables antialiasing, <code>1</code> to <code>4</code> sets the supersampling level (default <code>3</code>).</td><td>3dpfp, isohead, isobust, isobody</td></tr>
                            <tr><td><code>priority</code></td><td>Source order as digits: <code>1</code> Mojang, <code>2</code> Ely.by, <code>3</code> TLauncher, <code>4</code> SKMedix. <code>?priority=213</code> tries Ely.by, then Mojang, then TLauncher. Sources you leave out still run afterwards as fallbacks. Default is Mojang first. Repeated or unknown digits return 400.</td><td>Every endpoint, including the 3D viewer</td></tr>
                            <tr><td><code>default</code></td><td><code>404</code> returns 404 for unknown players instead of the default skin.</td><td>Every endpoint except the 3D viewer</td></tr>
                            <tr><td><code>animation</code></td><td><code>walk</code> (default), <code>run</code>, <code>idle</code>, <code>wave</code>, <code>fly</code>, <code>crouch</code>, <code>none</code></td><td>3D viewer</td></tr>
                            <tr><td><code>rotate</code></td><td><code>false</code> stops auto-rotation</td><td>3D viewer</td></tr>
                            <tr><td><code>bg</code></td><td><code>transparent</code> or an <code>RRGGBB</code> hex colour</td><td>3D viewer</td></tr>
                        </tbody>
                    </table>
                    <div class=""code-block"" style=""margin-top: 1.5rem;"">
                        <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/3dpfp/{username}?size=300&amp;model=slim&amp;priority=21</span></span>
                        <span class=""code-line""><span class=""method"">GET</span><span class=""url"">/body/{username}?size=300&amp;scale=0.6&amp;x=-20&amp;y=40</span></span>
                    </div>
                </div>
            </div>
        </main>

        <main id=""playground"" class=""tab-content"">
            <div class=""playground-container"">
                <div class=""controls"">
                    <div class=""control-group"">
                        <label for=""pg-username"">Username</label>
                        <input type=""text"" id=""pg-username"" value=""MegalodonUwU"" placeholder=""Minecraft or Ely.by username"">
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-type"">Type</label>
                        <select id=""pg-type"">
                            <option value=""avatar"">Avatar</option>
                            <option value=""bust"">Bust</option>
                            <option value=""body"">Body</option>
                            <option value=""isohead"">Isometric Head</option>
                            <option value=""isobust"">Isometric Bust</option>
                            <option value=""isobody"">Isometric Body</option>
                            <option value=""mini"">Mini (Chibi)</option>
                            <option value=""drops"">Drops</option>
                            <option value=""pfp"">Profile Picture</option>
                            <option value=""3dpfp"">3D Profile Picture</option>
                            <option value=""3d"">3D Viewer</option>
                            <option value=""skin"">Raw Skin</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-model"">Arm model</label>
                        <select id=""pg-model"">
                            <option value="""">Auto</option>
                            <option value=""classic"">Classic</option>
                            <option value=""slim"">Slim</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-view"">View</label>
                        <select id=""pg-view"">
                            <option value="""">Front</option>
                            <option value=""back"">Back</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-mirror"">Mirror</label>
                        <select id=""pg-mirror"">
                            <option value="""">Right (default)</option>
                            <option value=""left"">Left</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-size"">Size (px)</label>
                        <input type=""number"" id=""pg-size"" value=""180"" min=""8"" max=""512"">
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-priority"">Priority</label>
                        <input type=""text"" id=""pg-priority"" value="""" placeholder=""e.g. 213"" maxlength=""4"" inputmode=""numeric"">
                        <small style=""color: var(--text-secondary); font-size: 0.75rem;"">1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix</small>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-x"">Offset X (px)</label>
                        <input type=""number"" id=""pg-x"" value=""0"" step=""5"">
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-y"">Offset Y (px)</label>
                        <input type=""number"" id=""pg-y"" value=""0"" step=""5"">
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-yaw"">Yaw (-360 to 360&deg;)</label>
                        <input type=""number"" id=""pg-yaw"" value="""" placeholder=""default"" min=""-360"" max=""360"" step=""5"">
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-pitch"">Pitch (-90 to 90&deg;)</label>
                        <input type=""number"" id=""pg-pitch"" value="""" placeholder=""default"" min=""-90"" max=""90"" step=""5"">
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-scale"">Scale (0.1 to 4)</label>
                        <input type=""number"" id=""pg-scale"" value=""1"" min=""0.1"" max=""4"" step=""0.1"">
                    </div>
                </div>

                <div class=""controls"">
                    <div class=""control-group"">
                        <label for=""pg-hat"">Hat layer</label>
                        <select id=""pg-hat"">
                            <option value="""">Show</option>
                            <option value=""0"">Hide</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-jacket"">Jacket layer</label>
                        <select id=""pg-jacket"">
                            <option value="""">Show</option>
                            <option value=""0"">Hide</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-sleeves"">Sleeve layers</label>
                        <select id=""pg-sleeves"">
                            <option value="""">Show</option>
                            <option value=""0"">Hide</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-pants"">Pants layers</label>
                        <select id=""pg-pants"">
                            <option value="""">Show</option>
                            <option value=""0"">Hide</option>
                        </select>
                    </div>
                    <div class=""control-group"">
                        <label for=""pg-aa"">Antialiasing</label>
                        <select id=""pg-aa"">
                            <option value="""">Default (3x)</option>
                            <option value=""off"">Off</option>
                            <option value=""2"">2x</option>
                            <option value=""4"">4x</option>
                        </select>
                    </div>
                </div>

                <div class=""pg-result"">
                    <div id=""pg-2d"" class=""pg-2d"">
                        <img id=""pg-image"" src=""/avatar/MegalodonUwU?size=180"" class=""preview-image"" style=""width: auto; max-width: 100%; max-height: 300px;"">
                        <div id=""pg-error"" style=""display: none; color: #ef4444; font-weight: bold; text-align: center; padding: 2rem;"">
                            <div style=""font-size: 2rem; margin-bottom: 0.5rem;"">😕</div>
                            Skin not found
                        </div>
                    </div>
                    <iframe id=""pg-3d"" title=""3D skin viewer"" class=""preview-3d pg-3d"" src=""about:blank"" hidden></iframe>
                    <div class=""pg-url-display"" id=""pg-url"" onclick=""copyUrl()"" title=""Click to copy"">
                        /avatar/MegalodonUwU?size=180
                    </div>
                </div>
            </div>
        </main>

        <footer>
            <p>MegaSkins Beyond! &middot; Powered by .NET 9 &amp; ImageSharp</p>
            <p style=""opacity: 0.6; font-size: 0.8rem;"">Not affiliated with Ely.by, Minecraft, Mojang, or Microsoft.</p>
        </footer>
    </div>

    <script>
        function switchTab(tabId) {
            document.querySelectorAll('.tab-content').forEach(el => el.classList.remove('active'));
            document.querySelectorAll('.tab-btn').forEach(el => el.classList.remove('active'));
            
            document.getElementById(tabId).classList.add('active');
            event.target.classList.add('active');
        }

        // Wait for typing to pause; otherwise every partial name becomes a Mojang lookup.
        let updateTimer;
        ['pg-username', 'pg-size', 'pg-type', 'pg-model', 'pg-view', 'pg-mirror', 'pg-priority', 'pg-scale', 'pg-x', 'pg-y', 'pg-yaw', 'pg-pitch', 'pg-hat', 'pg-jacket', 'pg-sleeves', 'pg-pants', 'pg-aa'].forEach(id => {
            document.getElementById(id).addEventListener('input', () => {
                clearTimeout(updateTimer);
                updateTimer = setTimeout(updatePlayground, 350);
            });
        });

        const img = document.getElementById('pg-image');
        const errorMsg = document.getElementById('pg-error');

        img.onerror = function() {
            img.style.display = 'none';
            errorMsg.style.display = 'block';
        };

        img.onload = function() {
            // Flat pixel art stays crisp when enlarged; everything else, and any shrinking, uses smooth scaling.
            const flat = ['avatar', 'bust', 'body', 'pfp', 'mini', 'skin'].includes(document.getElementById('pg-type').value);
            img.style.imageRendering = flat && img.clientWidth > img.naturalWidth ? 'pixelated' : 'auto';
            img.style.display = 'block';
            errorMsg.style.display = 'none';
        };

        function updatePlayground() {
            const username = encodeURIComponent(document.getElementById('pg-username').value.trim() || 'MegalodonUwU');
            const size = document.getElementById('pg-size').value;
            const type = document.getElementById('pg-type').value;
            
            // The raw skin and the 3D viewer don't take a size
            const sizeless = type === 'skin' || type === '3d';
            document.getElementById('pg-size').parentElement.style.opacity = sizeless ? '0.5' : '1';
            document.getElementById('pg-size').disabled = sizeless;

            // model only affects the rendered bodies; priority affects every endpoint
            const modelAware = ['bust', 'body', '3dpfp', 'isohead', 'isobust', 'isobody', 'mini', 'drops'].includes(type);
            document.getElementById('pg-model').disabled = !modelAware;
            document.getElementById('pg-model').parentElement.style.opacity = modelAware ? '1' : '0.5';

            const params = new URLSearchParams();
            if (!sizeless) params.set('size', size);
            const model = document.getElementById('pg-model').value;
            if (modelAware && model) params.set('model', model);
            // scale and offsets only apply to the rendered images
            const framed = type !== 'skin' && type !== '3d';
            ['pg-scale', 'pg-x', 'pg-y'].forEach(id => {
                const el = document.getElementById(id);
                el.disabled = !framed;
                el.parentElement.style.opacity = framed ? '1' : '0.5';
            });
            if (framed) {
                const scale = document.getElementById('pg-scale').value;
                if (scale && Number(scale) !== 1) params.set('scale', scale);
                ['x', 'y'].forEach(k => {
                    const v = document.getElementById('pg-' + k).value;
                    if (v && Number(v) !== 0) params.set(k, v);
                });
            }
            // camera angles only apply to the 3D renders; blank keeps the default angle
            const angled = ['3dpfp', 'isohead', 'isobust', 'isobody'].includes(type);
            ['yaw', 'pitch'].forEach(k => {
                const el = document.getElementById('pg-' + k);
                el.disabled = !angled;
                el.parentElement.style.opacity = angled ? '1' : '0.5';
                if (angled && el.value !== '') params.set(k, el.value);
            });
            // layer toggles apply to the 3D and styled renders; aa to 3D only
            const styled = type === 'mini' || type === 'drops';
            const enable = {
                hat: angled || styled, jacket: angled || styled, sleeves: angled || styled, pants: angled || styled,
                aa: angled
            };
            Object.keys(enable).forEach(k => {
                const el = document.getElementById('pg-' + k);
                el.disabled = !enable[k];
                el.parentElement.style.opacity = enable[k] ? '1' : '0.5';
                if (enable[k] && el.value !== '') params.set(k, el.value);
            });
            // view and mirror: body, mini and drops
            const viewable = type === 'body' || type === 'mini' || type === 'drops';
            const mirrorable = viewable;
            [['view', viewable], ['mirror', mirrorable]].forEach(([k, on]) => {
                const el = document.getElementById('pg-' + k);
                el.disabled = !on;
                el.parentElement.style.opacity = on ? '1' : '0.5';
                if (on && el.value) params.set(k, el.value);
            });
            const priority = document.getElementById('pg-priority').value.trim();
            if (priority) params.set('priority', priority);
            const query = params.toString() ? `?${params}` : '';

            let url;
            if (type === 'skin') url = `/skin/${username}${query}`;
            else if (type === '3d') url = `/3d/${username}${query}`;
            else url = `/${type}/${username}${query}`;

            const preview2d = document.getElementById('pg-2d');
            const viewer3d = document.getElementById('pg-3d');
            if (type === '3d') {
                preview2d.hidden = true;
                viewer3d.hidden = false;
                const frameUrl = `${url}${query ? '&' : '?'}bg=transparent`;
                if (viewer3d.getAttribute('src') !== frameUrl) viewer3d.src = frameUrl;
            } else {
                viewer3d.hidden = true;
                // Unload the viewer so it isn't rendering WebGL frames while hidden
                if (viewer3d.getAttribute('src') !== 'about:blank') viewer3d.src = 'about:blank';
                preview2d.hidden = false;
                img.src = url;
            }

            document.getElementById('pg-url').textContent = window.location.origin + url;
        }

        function copyUrl() {
            const url = document.getElementById('pg-url').textContent;
            navigator.clipboard.writeText(url).then(() => {
                const original = document.getElementById('pg-url').style.color;
                document.getElementById('pg-url').style.color = '#4ade80';
                setTimeout(() => {
                    document.getElementById('pg-url').style.color = original;
                }, 500);
            });
        }
        
        // Initialize
        updatePlayground();
    </script>
</body>
</html>";

        return Content(html.Replace("{{VERSION}}", version), "text/html");
    }

    [HttpGet("favicon.ico")]
    public IActionResult Favicon()
    {
        var referer = Request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath.Trim('/');
            
            // Check all possible API paths and extract username
            // Order matters - check longer prefixes first 
            string[] prefixes = ["avatar/", "head/", "skin/", "bust/", "3dpfp/", "pfp/", "isohead/", "isobust/", "isobody/", "mini/", "drops/", "body/", "download/", "3d/"];
            
            foreach (var prefix in prefixes)
            {
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var remaining = path.Substring(prefix.Length);
                    // Username is the first segment after the prefix (before any / or ?)
                    var username = remaining.Split('/')[0].Split('?')[0].Split('.')[0];
                    
                    if (!string.IsNullOrEmpty(username))
                    {
                        return Redirect($"/avatar/{username}?size=64");
                    }
                }
            }
        }

        return Redirect("https://minotar.net/skin/MegalodonOwO/64");
    }

    [HttpGet("robots.txt")]
    public IActionResult Robots()
    {
        var content = "User-agent: *\nAllow: /$\nDisallow: /";
        return Content(content, "text/plain");
    }
}
