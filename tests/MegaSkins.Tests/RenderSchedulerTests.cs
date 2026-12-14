using MegaSkins.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MegaSkins.Tests;

public class RenderSchedulerTests
{
    private static RenderScheduler Scheduler(int concurrency, int queue) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Render:MaxConcurrency"] = concurrency.ToString(),
            ["Render:MaxQueue"] = queue.ToString()
        }).Build());

    [Fact]
    public async Task Requests_for_the_same_image_share_one_render()
    {
        var scheduler = Scheduler(2, 10);
        var release = new ManualResetEventSlim();
        var renders = 0;
        byte[] Render() { Interlocked.Increment(ref renders); release.Wait(); return new byte[] { 1 }; }

        var tasks = Enumerable.Range(0, 10).Select(_ => scheduler.RunAsync("same", Render, default)).ToList();
        await Task.Delay(100);
        release.Set();
        await Task.WhenAll(tasks);

        Assert.Equal(1, renders);
    }

    [Fact]
    public async Task No_more_renders_run_at_once_than_the_limit()
    {
        var scheduler = Scheduler(2, 50);
        int running = 0, peak = 0;
        byte[] Render()
        {
            var now = Interlocked.Increment(ref running);
            int seen;
            while (now > (seen = Volatile.Read(ref peak)) && Interlocked.CompareExchange(ref peak, now, seen) != seen) { }
            Thread.Sleep(30);
            Interlocked.Decrement(ref running);
            return new byte[] { 1 };
        }

        await Task.WhenAll(Enumerable.Range(0, 12).Select(i => scheduler.RunAsync($"k{i}", Render, default)));

        Assert.True(peak <= 2, $"peak concurrency was {peak}");
    }

    [Fact]
    public async Task A_full_queue_is_rejected_instead_of_growing()
    {
        var scheduler = Scheduler(1, 1);
        var release = new ManualResetEventSlim();
        byte[] Slow() { release.Wait(); return new byte[] { 1 }; }

        var running = scheduler.RunAsync("a", Slow, default);
        await Task.Delay(50);
        var queued = scheduler.RunAsync("b", Slow, default);
        await Task.Delay(50);

        await Assert.ThrowsAsync<RenderBusyException>(() => scheduler.RunAsync("c", Slow, default));

        release.Set();
        await Task.WhenAll(running, queued);
    }

    [Fact]
    public async Task A_failed_render_fails_its_waiters_and_can_be_retried()
    {
        var scheduler = Scheduler(1, 10);
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.RunAsync("k", () => throw new InvalidOperationException(), default));
        Assert.Equal(new byte[] { 7 }, await scheduler.RunAsync("k", () => new byte[] { 7 }, default));
    }

    [Fact]
    public async Task A_waiter_can_stop_waiting_without_cancelling_the_render()
    {
        var scheduler = Scheduler(1, 10);
        var release = new ManualResetEventSlim();
        var leader = scheduler.RunAsync("k", () => { release.Wait(); return new byte[] { 1 }; }, default);
        await Task.Delay(50);

        using var cts = new CancellationTokenSource(50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scheduler.RunAsync("k", () => new byte[] { 2 }, cts.Token));

        release.Set();
        Assert.Equal(new byte[] { 1 }, await leader);
    }
}
