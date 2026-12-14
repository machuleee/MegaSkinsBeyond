using MegaSkins.Services;
using Xunit;

namespace MegaSkins.Tests;

public class SkinServiceTests
{
    private static readonly SkinContext Skin = new(Skins.Steve(), false);

    [Fact]
    public async Task Concurrent_lookups_for_one_player_share_one_upstream_call()
    {
        var gate = new TaskCompletionSource();
        var source = new FakeSource(1, "A") { Handler = async _ => { await gate.Task; return Skin; } };
        var service = Skins.Service(source);

        var lookups = Enumerable.Range(0, 20).Select(_ => service.LookupAsync("Notch")).ToList();
        gate.SetResult();
        var results = await Task.WhenAll(lookups);

        Assert.Equal(1, source.Calls);
        Assert.All(results, r => Assert.Equal(SkinLookupStatus.Found, r.Status));
    }

    [Fact]
    public async Task One_callers_cancellation_does_not_fail_the_others()
    {
        var gate = new TaskCompletionSource();
        var source = new FakeSource(1, "A") { Handler = async _ => { await gate.Task; return Skin; } };
        var service = Skins.Service(source);

        using var cts = new CancellationTokenSource();
        var cancelled = service.LookupAsync("Notch", null, cts.Token);
        var patient = service.LookupAsync("Notch");
        cts.Cancel();
        gate.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        Assert.Equal(SkinLookupStatus.Found, (await patient).Status);
    }

    [Fact]
    public async Task Unknown_player_is_NotFound_and_the_miss_is_cached()
    {
        var source = new FakeSource(1, "A");
        var service = Skins.Service(source);

        Assert.Equal(SkinLookupStatus.NotFound, (await service.LookupAsync("nobody")).Status);
        Assert.Equal(SkinLookupStatus.NotFound, (await service.LookupAsync("nobody")).Status);
        Assert.Equal(1, source.Calls);
    }

    [Fact]
    public async Task A_source_that_is_down_is_Unavailable_not_NotFound()
    {
        var down = new FakeSource(1, "Down") { Handler = _ => throw new SkinSourceUnavailableException("429") };
        var empty = new FakeSource(2, "Empty");
        var service = Skins.Service(down, empty);

        var result = await service.LookupAsync("Notch");

        Assert.Equal(SkinLookupStatus.Unavailable, result.Status);
        Assert.Null(result.Context);
    }

    [Fact]
    public async Task A_later_source_still_wins_when_an_earlier_one_is_down()
    {
        var down = new FakeSource(1, "Down") { Handler = _ => throw new HttpRequestException("boom") };
        var good = new FakeSource(2, "Good") { Handler = _ => Task.FromResult<SkinContext?>(Skin) };
        var service = Skins.Service(down, good);

        Assert.Equal(SkinLookupStatus.Found, (await service.LookupAsync("Notch")).Status);
    }

    [Fact]
    public async Task First_source_in_priority_order_wins()
    {
        var a = new FakeSource(1, "A") { Handler = _ => Task.FromResult<SkinContext?>(new SkinContext(Skins.Steve(), false)) };
        var b = new FakeSource(2, "B") { Handler = _ => Task.FromResult<SkinContext?>(new SkinContext(Skins.Steve(), true)) };
        var service = Skins.Service(a, b);

        Assert.False((await service.LookupAsync("x")).Context!.IsSlim);
        Assert.True((await service.LookupAsync("x", "21")).Context!.IsSlim);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("21", true)]
    [InlineData("1", true)]
    [InlineData("11", false)]
    [InlineData("9", false)]
    [InlineData("a", false)]
    public void Priority_validation(string? priority, bool valid)
    {
        var service = Skins.Service(new FakeSource(1, "A"), new FakeSource(2, "B"));
        Assert.Equal(valid, service.TryParsePriority(priority));
    }
}
