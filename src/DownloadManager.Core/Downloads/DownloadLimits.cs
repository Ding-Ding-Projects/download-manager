namespace DownloadManager.Core.Downloads;

/// <summary>Download settings that match JDownloader's general download options.</summary>
public sealed record DownloadLimits
{
    /// <summary>How many downloads run at the same time (1 to 20).</summary>
    public int MaxParallelDownloads { get; init; } = 4;
    /// <summary>How many byte-range chunks one file may use (1 to 20).</summary>
    public int ChunksPerFile { get; init; } = 4;
    /// <summary>A speed cap shared by every download on this PC; 0 means no cap.</summary>
    public long GlobalSpeedLimitBytesPerSecond { get; init; }
    /// <summary>How many downloads from one host run at the same time; 0 means no limit.</summary>
    public int MaxParallelPerHost { get; init; }
}

/// <summary>A gate whose size can change while downloads wait on it.</summary>
internal sealed class ResizableGate
{
    private readonly object _sync = new();
    private readonly List<(int Priority, long Order, TaskCompletionSource Waiter)> _waiting = [];
    private long _order;
    private int _limit;
    private int _running;

    public ResizableGate(int limit) => _limit = Math.Max(1, limit);

    public void SetLimit(int limit)
    {
        lock (_sync)
        {
            _limit = Math.Max(1, limit);
            ReleaseWaiters();
        }
    }

    /// <summary>Waits for a slot; a lower priority number is served first, then first come first served.</summary>
    public async Task WaitAsync(CancellationToken token, int priority = 2)
    {
        TaskCompletionSource waiter;
        lock (_sync)
        {
            if (_running < _limit)
            {
                _running++;
                return;
            }
            waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting.Add((priority, _order++, waiter));
        }
        using (token.Register(() => waiter.TrySetCanceled(token)))
        {
            try
            {
                await waiter.Task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                lock (_sync)
                {
                    // The slot may have been handed over just as the wait was canceled.
                    if (waiter.Task.IsCompletedSuccessfully) { _running--; ReleaseWaiters(); }
                }
                throw;
            }
        }
    }

    public void Release()
    {
        lock (_sync)
        {
            _running = Math.Max(0, _running - 1);
            ReleaseWaiters();
        }
    }

    private void ReleaseWaiters()
    {
        while (_running < _limit && _waiting.Count > 0)
        {
            var best = 0;
            for (var index = 1; index < _waiting.Count; index++)
                if (_waiting[index].Priority < _waiting[best].Priority ||
                    (_waiting[index].Priority == _waiting[best].Priority && _waiting[index].Order < _waiting[best].Order))
                    best = index;
            var next = _waiting[best].Waiter;
            _waiting.RemoveAt(best);
            if (next.TrySetResult()) _running++;
        }
    }
}

/// <summary>A shared byte budget per second across every running download.</summary>
internal sealed class GlobalRateLimiter
{
    private readonly object _sync = new();
    private long _limit;
    private long _consumed;
    private DateTimeOffset _windowStart = DateTimeOffset.UtcNow;

    public void SetLimit(long bytesPerSecond)
    {
        lock (_sync)
        {
            _limit = Math.Max(0, bytesPerSecond);
            _consumed = 0;
            _windowStart = DateTimeOffset.UtcNow;
        }
    }

    public async Task ConsumeAsync(long bytes, CancellationToken token)
    {
        TimeSpan wait;
        lock (_sync)
        {
            if (_limit <= 0) return;
            var now = DateTimeOffset.UtcNow;
            // Keep the window short so a changed limit or a pause does not build up a large credit.
            if (now - _windowStart > TimeSpan.FromSeconds(2))
            {
                _consumed = 0;
                _windowStart = now;
            }
            _consumed += bytes;
            var due = _windowStart + TimeSpan.FromSeconds(_consumed / (double)_limit);
            wait = due - now;
        }
        if (wait > TimeSpan.FromMilliseconds(10)) await Task.Delay(wait, token).ConfigureAwait(false);
    }
}
