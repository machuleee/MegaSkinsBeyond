# MegaSkins

A high-performance, Minotar-like skin API for Minecraft players, built with `.NET 9` and `SixLabors.ImageSharp`, with an embeddable 3D viewer.

## Features

- **Multiple Skin Sources**: Tries Mojang first, then Ely.by, SKMedix, and TLauncher by default, so players with skins available from those providers can render. Use `?priority=` to change the order for a request.
- **Smart Rendering**:
  - **Avatar**: 2D Face + Hat layer.
  - **Bust**: Head & Shoulders view with armor layer.
  - **Full Body**: Front and Back views of the complete skin.
- **3D Viewer**: An interactive, animated 3D model you can embed with an iframe (powered by [skinview3d](https://github.com/bs-community/skinview3d)).
- **Slim Skin Support**: Automatically detects and correctly renders "Alex" (slim/3px arm) models from whichever source answered.
- **Dynamic Favicons**: Browser tabs show the avatar of the user being viewed via smart headers and routing.
- **Performance**: In-memory caching for skin data to reduce external API calls.

## Prerequisites

- .NET 9 SDK
- AspNet Runtime 9

## Running

1. Restore dependencies:
   ```bash
   dotnet restore
   ```

2. Run the application:
   ```bash
   dotnet run
   ```

3. Open `http://localhost:5000` in your browser.

### Docker

```bash
docker build -t megaskins .
docker run -d -p 8080:8080 megaskins
```

The container listens on port `8080` and runs as a non-root user.

## API Endpoints

Avatar, bust, body and `/3dpfp` endpoints take `?scale=` (0.1 to 4, default 1) to zoom the character inside the image, and `?x=` / `?y=` (whole pixels, -2048 to 2048, default 0) to move it; positive x is right and positive y is down. The image keeps its size, the background stays transparent and anything pushed outside is cropped. Offsets are applied after scaling. Out-of-range or non-numeric values return 400. Example: `/body/Notch?size=300&scale=0.6&x=-20&y=40`.

Body and bust endpoints also take `?model=slim|classic` to override the detected arm model (default: source metadata, then pixel detection).

All image and skin endpoints, and the 3D viewer, take `?priority=` to choose which skin source is tried first. Each digit is a source: `1` Mojang, `2` Ely.by, `3` TLauncher, `4` SKMedix. `?priority=213` tries Ely.by, then Mojang, then TLauncher, and sources you leave out are still used afterwards as fallbacks in the default order. The default is Mojang, Ely.by, SKMedix, TLauncher. Repeated or unknown digits return 400.

Image endpoints send `Cache-Control: public, max-age=300` and an `ETag`; a matching `If-None-Match` gets `304`. Finished renders are also kept in memory for 5 minutes (64 MB cap), so repeat requests skip the render.

Unknown players get the default Steve skin (bundled, so it never depends on another service). `?default=404` on any image or skin endpoint returns 404 for unknown players instead.

`GET /health` returns `{"status":"ok"}` for health checks.

Requests are limited to 120 per minute per client IP (HTTP 429 with `Retry-After`). Set `RateLimit__PermitsPerMinute` to change it, or `0` to turn it off. `/health` is never limited.

Image endpoints take an optional `size` (min 8, max 512). It defaults to 64 for avatars and 100 for busts and bodies.

### Avatar
```
GET /avatar/{username}?size={pixels}
GET /{username}/{size}
GET /{username}/{size}.png
```
Returns the standard face view (8x8 head + hat).

### Bust
```
GET /bust/{username}?size={pixels}
GET /bust/{username}/{size}
GET /bust/{username}/{size}.png
```
Returns a head and shoulders render, including the second layer.

### Profile Picture
```
GET /pfp/{username}?size={pixels}
GET /pfp/{username}/{size}
GET /pfp/{username}/{size}.png
```
Returns a stylized 20x20 pixel-art bust (head and shoulders) with light shading as a transparent PNG, scaled with nearest-neighbor (default 128px). Works with legacy 64x32 skins. Ported from [tinybrickboy/mcskin-api](https://github.com/tinybrickboy/mcskin-api) (MIT).

### 3D Profile Picture
```
GET /3dpfp/{username}?size={pixels}
GET /3dpfp/{username}/{size}
GET /3dpfp/{username}/{size}.png
```
Returns a big-head 3D bust as a transparent PNG, rendered from a fixed camera angle (default 256px). Supports `?model=slim|classic`. Renderer ported from [tinybrickboy/mcskin-api](https://github.com/tinybrickboy/mcskin-api) (MIT).

### Isometric Head
```
GET /isohead/{username}?size={pixels}&yaw=-45&pitch=35.264
GET /isohead/{username}/{size}
GET /isohead/{username}/{size}.png
```
Returns the head (with hat layer) as an isometric cube on a transparent PNG, using an orthographic camera (default 256px). `?yaw=` (-360 to 360) and `?pitch=` (-90 to 90) rotate the camera in degrees; the defaults are -45 and 35.264. `/3dpfp` takes the same `yaw` and `pitch` (defaults -38 and 33). Out-of-range values return 400.

### Body
```
GET /body/{username}?size={pixels}
GET /body/{username}/{size}
GET /body/{username}/{size}.png
```
Returns the full body, front by default. Add `?view=back` for the back view and `?mirror=left` to flip it horizontally.

### Mini (Chibi) and Drops
```
GET /mini/{username}?size={pixels}
GET /drops/{username}?size={pixels}
```
Flat pixel-art styles (default 128px). Both take the layer toggles (`hat`, `jacket`, `sleeves`, `pants`, `lsleeve`, `rsleeve`, `lpants`, `rpants`) and `?mirror=left|right` (`left` flips horizontally, `right` is the default). `/mini` also takes `?view=front|back` (default front). Other values return 400.

### 3D Viewer
```
GET /3d/{username}
GET /3d/{username}?animation=run&rotate=false&bg=transparent
```
Returns an interactive 3D viewer page. Drag to rotate, scroll to zoom.

| Query | Values | Default |
|---|---|---|
| `animation` | `walk`, `run`, `idle`, `wave`, `fly`, `crouch`, `none` | `walk` |
| `rotate` | `false` stops auto-rotation | on |
| `bg` | `transparent`, or an `RRGGBB` hex colour | `0f172a` |

Embed it anywhere:
```html
<iframe src="https://your-host/3d/MegalodonUwU?bg=transparent" width="300" height="400" style="border:0"></iframe>
```

### Raw Skin
```
GET /skin/{username}
GET /download/{username}
```
Returns the unmodified skin texture. `/download/` forces a file download. `/skin/` also sends an `X-Skin-Model: slim | classic` header.

## Project Structure

- `Controllers/`:
  - `AvatarController.cs`: Handles image generation endpoints.
  - `ViewerController.cs`: Serves the embeddable 3D viewer.
  - `HomeController.cs`: Serves the index page and handles favicon logic.
- `Services/`:
  - `SkinService.cs`: Tries the configured sources in order, caches hits and misses, and serves the bundled default skin.
  - `MojangService.cs`: Username -> UUID -> texture lookup against Mojang (default first).
  - `ElyByService.cs`, `SkMedixService.cs`, `TLauncherService.cs`: Fetch skins and model metadata from the fallback providers.
  - `ImageProcessingService.cs`: Handles cropping, resizing, and compositing using ImageSharp.
- `Program.cs`: Application entry point and dependency injection configuration.

## Credits

MegaSkins started as a fork of [Elytar](https://github.com/xxanqw/Elytar) by Іван Потієнко, released under the MIT License. The 3D viewer uses [skinview3d](https://github.com/bs-community/skinview3d) (MIT).

Not affiliated with Ely.by, Minecraft, Mojang, or Microsoft.
