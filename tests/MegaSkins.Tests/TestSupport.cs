using MegaSkins.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace MegaSkins.Tests;

/// <summary>A skin source whose answers the test controls.</summary>
public sealed class FakeSource : ISkinSource
{
    public FakeSource(int id, string name) { Id = id; Name = name; }
    public int Id { get; }
    public string Name { get; }
    public int Calls;
    public Func<string, Task<SkinContext?>> Handler { get; set; } = _ => Task.FromResult<SkinContext?>(null);

    public Task<SkinContext?> GetSkinContextAsync(string username, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref Calls);
        return Handler(username);
    }
}

public static class Skins
{
    /// <summary>The bundled Steve skin, a real 64x64 PNG.</summary>
    public static byte[] Steve()
    {
        using var stream = typeof(SkinService).Assembly.GetManifestResourceStream("steve.png")!;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    public static SkinService Service(params ISkinSource[] sources) =>
        new(sources, null!, new MemoryCache(new MemoryCacheOptions()), NullLogger<SkinService>.Instance);
}

/// <summary>Boots the real app with its skin sources swapped for fakes, so tests never touch the network.</summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    public FakeSource Source { get; } = new(1, "Fake") { Handler = _ => Task.FromResult<SkinContext?>(new SkinContext(Skins.Steve(), false)) };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("RateLimit:PermitsPerMinute", "0");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ISkinSource>();
            services.AddSingleton<ISkinSource>(Source);
        });
    }
}
