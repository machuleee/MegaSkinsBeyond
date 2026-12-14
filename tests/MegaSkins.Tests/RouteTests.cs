using System.Net;
using MegaSkins.Controllers;
using Xunit;

namespace MegaSkins.Tests;

public class RouteTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _factory;
    private readonly HttpClient _client;

    public RouteTests(AppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public static IEnumerable<object[]> Styles() =>
        new[] { "avatar", "body", "bust", "pfp", "3dpfp", "isohead", "isobust", "isobody", "mini", "drops" }
            .Select(s => new object[] { s });

    [Theory, MemberData(nameof(Styles))]
    public async Task Every_style_answers_all_three_path_shapes_and_the_query_size(string style)
    {
        foreach (var path in new[] { $"/{style}/Notch", $"/{style}/Notch/64", $"/{style}/Notch/64.png", $"/{style}/Notch?size=64" })
        {
            var response = await _client.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} -> {(int)response.StatusCode}");
            Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory, MemberData(nameof(Styles))]
    public async Task Path_size_and_query_size_render_the_same_image(string style)
    {
        var a = await _client.GetByteArrayAsync($"/{style}/Notch/72");
        var b = await _client.GetByteArrayAsync($"/{style}/Notch?size=72");
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("/avatar/Notch?size=7")]
    [InlineData("/avatar/Notch?size=513")]
    [InlineData("/avatar/Notch?size=abc")]
    [InlineData("/avatar/Notch/abc")]
    [InlineData("/avatar/bad%20name")]
    [InlineData("/avatar/Notch?priority=99")]
    [InlineData("/body/Notch?view=sideways")]
    public async Task Bad_input_is_a_400(string path) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync(path)).StatusCode);

    [Fact]
    public async Task Renders_are_deterministic_and_carry_an_ETag_that_gives_304()
    {
        var first = await _client.GetAsync("/3dpfp/Notch/128");
        var etag = first.Headers.ETag;
        Assert.NotNull(etag);

        var request = new HttpRequestMessage(HttpMethod.Get, "/3dpfp/Notch/128");
        request.Headers.IfNoneMatch.Add(etag!);
        Assert.Equal(HttpStatusCode.NotModified, (await _client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Skin_endpoint_reports_the_model_header()
    {
        var response = await _client.GetAsync("/skin/Notch");
        Assert.Equal("classic", response.Headers.GetValues("X-Skin-Model").Single());
    }

    [Fact]
    public async Task Unknown_player_gets_the_default_skin_or_404_with_default_404()
    {
        _factory.Source.Handler = _ => Task.FromResult<MegaSkins.Services.SkinContext?>(null);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/avatar/ghost-a")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/avatar/ghost-a?default=404")).StatusCode);
    }

    [Fact]
    public async Task Outage_serves_the_fallback_briefly_and_503_with_default_404()
    {
        _factory.Source.Handler = _ => throw new MegaSkins.Services.SkinSourceUnavailableException("down");

        var fallback = await _client.GetAsync("/avatar/ghost-b");
        Assert.Equal(HttpStatusCode.OK, fallback.StatusCode);
        Assert.Equal("public, max-age=20", fallback.Headers.CacheControl?.ToString());

        var strict = await _client.GetAsync("/avatar/ghost-b?default=404");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, strict.StatusCode);
    }

    [Fact]
    public async Task An_outage_fallback_is_not_stored_in_the_render_cache_but_a_normal_render_is()
    {
        var cache = _factory.Services.GetService(typeof(MegaSkins.Services.RenderCache)) as MegaSkins.Services.RenderCache;

        _factory.Source.Handler = _ => throw new MegaSkins.Services.SkinSourceUnavailableException("down");
        await _client.GetAsync("/avatar/ghost-c/64");
        Assert.False(cache!.TryGet("/avatar/ghost-c/64", out _));

        _factory.Source.Handler = _ => Task.FromResult<MegaSkins.Services.SkinContext?>(new MegaSkins.Services.SkinContext(Skins.Steve(), false));
        var ok = await _client.GetAsync("/avatar/healthy-d/64");
        Assert.Equal("public, max-age=300, s-maxage=900, stale-while-revalidate=600", ok.Headers.CacheControl?.ToString());
        Assert.True(cache.TryGet("/avatar/healthy-d/64", out _));
    }

    [Theory]
    [InlineData("Notch", true)]
    [InlineData("a_b-c.d", true)]
    [InlineData("", false)]
    [InlineData("a b", false)]
    [InlineData("a/b", false)]
    public void Username_validation(string name, bool valid) =>
        Assert.Equal(valid, AvatarController.IsValidUsername(name));
}
