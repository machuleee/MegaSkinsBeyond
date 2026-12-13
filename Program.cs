using MegaSkins.Services;
using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<RenderCache>();

// Per-client request limit. Set RateLimit:PermitsPerMinute to 0 to turn it off.
var permitsPerMinute = builder.Configuration.GetValue("RateLimit:PermitsPerMinute", 120);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        return ValueTask.CompletedTask;
    };
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
    {
        if (permitsPerMinute <= 0 || http.Request.Path == "/health")
            return RateLimitPartition.GetNoLimiter("unlimited");

        return RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

// Railway terminates TLS at its proxy. Trust its X-Forwarded-* headers so the client IP (rate limiting)
// and scheme (links) are the real ones. The proxy appends to X-Forwarded-For, so a client can't spoof it.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

const string UserAgent = "MegaSkins/1.0 (+https://github.com/sepkko/MegaSkinsBeyond)";

builder.Services.AddHttpClient(HttpClients.ElyBy, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

builder.Services.AddHttpClient(HttpClients.TLauncher, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

builder.Services.AddHttpClient(HttpClients.Skmedix, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);

    client.DefaultRequestHeaders.UserAgent.Clear();
    client.DefaultRequestHeaders.UserAgent.ParseAdd("sklauncher/3.2");
});

builder.Services.AddHttpClient(HttpClients.Mojang, client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});


builder.Services.AddHttpClient(HttpClients.Textures, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
});

// Registration order is the default priority: the first source that answers wins.
// Mojang is primary, so premium players get their real skin; the others cover names only they know.
// Callers can reorder per request with ?priority= (1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix).
builder.Services.AddSingleton<ISkinSource, MojangService>();
builder.Services.AddSingleton<ISkinSource, ElyByService>();
builder.Services.AddSingleton<ISkinSource, SkmedixService>();
builder.Services.AddSingleton<ISkinSource, TLauncherService>();
builder.Services.AddSingleton<ISkinService, SkinService>();

builder.Services.AddScoped<IImageProcessingService, ImageProcessingService>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseRateLimiter();

app.Use(async (context, next) =>
{
    var version = Assembly.GetEntryAssembly()
        ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
        ?.InformationalVersion;

    if (!string.IsNullOrEmpty(version) && version.Contains('+'))
    {
        version = version.Split('+')[0];
    }

    context.Response.Headers.Append("X-MegaSkins-Version", version ?? "0.0.0");
    await next();
});

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Json(new { status = "ok" }));

app.Run();
