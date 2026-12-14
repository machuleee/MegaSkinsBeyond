using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MegaSkins.Services;

/// <summary>
/// Draws a few throwaway images at startup so the first real request doesn't pay for JIT compilation
/// and the first-use costs inside the image libraries.
/// </summary>
public sealed class WarmUpService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<WarmUpService> _logger;

    public WarmUpService(IServiceProvider services, ILogger<WarmUpService> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Run in the background: the server should accept traffic while this finishes.
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _services.CreateScope();
                var skins = scope.ServiceProvider.GetRequiredService<ISkinService>();
                var images = scope.ServiceProvider.GetRequiredService<IImageProcessingService>();

                var bytes = await skins.GetDefaultSkinAsync(cancellationToken);
                if (bytes == null) return;

                using var skin = Image.Load<Rgba32>(bytes);
                using var a = images.GetAvatar(skin, 64);
                using var b = images.GetSkinFront(skin, 64, false);
                using var c = images.Get3DAvatar(skin, 64, false);
                using var d = images.GetIsometricBody(skin, 64, false);
                using var ms = new MemoryStream();
                await c.SaveAsPngAsync(ms, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Warm-up failed; the first requests will just be slower");
            }
        }, CancellationToken.None);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
