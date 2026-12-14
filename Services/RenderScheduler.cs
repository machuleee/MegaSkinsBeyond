using System.Collections.Concurrent;

namespace MegaSkins.Services;

/// <summary>Thrown when too many renders are already waiting; the caller should answer 503.</summary>
public sealed class RenderBusyException : Exception
{
    public RenderBusyException() : base("Too many renders are queued.") { }
}

/// <summary>
/// Runs CPU-heavy renders without letting a burst starve the server:
/// at most <c>Render:MaxConcurrency</c> run at once (default: one per core), at most <c>Render:MaxQueue</c> wait,
/// and requests for the same image share one render instead of each doing their own.
/// </summary>
public sealed class RenderScheduler
{
    private readonly SemaphoreSlim _gate;
    private readonly int _maxQueue;
    private readonly ConcurrentDictionary<string, Task<byte[]>> _inFlight = new();
    private int _waiting;

    public RenderScheduler(IConfiguration configuration)
    {
        var concurrency = Math.Max(1, configuration.GetValue("Render:MaxConcurrency", Environment.ProcessorCount));
        _maxQueue = Math.Max(1, configuration.GetValue("Render:MaxQueue", concurrency * 16));
        _gate = new SemaphoreSlim(concurrency, concurrency);
    }

    /// <summary>Renders currently waiting for a free slot.</summary>
    public int Waiting => Volatile.Read(ref _waiting);

    /// <summary>
    /// Runs <paramref name="render"/> for <paramref name="key"/>, or waits for the render already running for it.
    /// The first caller does the work and keeps its request alive until it finishes, because <paramref name="render"/>
    /// may read from that request; later callers only wait, and each stops waiting when its own request is aborted.
    /// </summary>
    public async Task<byte[]> RunAsync(string key, Func<byte[]> render, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var existing = _inFlight.GetOrAdd(key, tcs.Task);
        if (!ReferenceEquals(existing, tcs.Task))
            return await existing.WaitAsync(cancellationToken);

        // Nobody may ever await this task if no one else joined; don't let a failure go unobserved.
        _ = tcs.Task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);

        try
        {
            if (Interlocked.Increment(ref _waiting) > _maxQueue)
            {
                Interlocked.Decrement(ref _waiting);
                throw new RenderBusyException();
            }

            await _gate.WaitAsync(CancellationToken.None);
            Interlocked.Decrement(ref _waiting);
            try
            {
                var png = await Task.Run(render, CancellationToken.None);
                tcs.SetResult(png);
                return png;
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            tcs.TrySetException(ex);
            throw;
        }
        finally
        {
            _inFlight.TryRemove(key, out _);
        }
    }
}
