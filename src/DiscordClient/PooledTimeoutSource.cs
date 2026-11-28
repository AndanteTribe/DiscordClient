#if !NET6_0_OR_GREATER

using System.Diagnostics;

namespace AndanteTribe.Api.Discord;

internal sealed class PooledTimeoutSource : IDisposable
{
    private readonly object _gate = new();
    private Timer? _timer;
    private long _deadline = Timeout.Infinite;
    private bool _canceling;

    private static long NowMilliseconds => (long)(Stopwatch.GetTimestamp() * (1000.0 / Stopwatch.Frequency));

    public readonly CancellationTokenSource Source = new();

    public void CancelAfter(TimeSpan timeout)
    {
        lock (_gate)
        {
            if (timeout == Timeout.InfiniteTimeSpan)
            {
                _deadline = Timeout.Infinite;
                _ = _timer?.Change(Timeout.Infinite, Timeout.Infinite);
                return;
            }

            _timer ??= CreateTimer();
            var milliseconds = (long)timeout.TotalMilliseconds;
            _deadline = NowMilliseconds + milliseconds;
            _ = _timer.Change(milliseconds, Timeout.Infinite);
        }
    }

    private Timer CreateTimer()
    {
        // A pooled timer must not retain the first caller's execution context.
        if (ExecutionContext.IsFlowSuppressed())
        {
            return Create();
        }

        using var flow = ExecutionContext.SuppressFlow();
        return Create();

        Timer Create() => new(static state => ((PooledTimeoutSource)state!).OnTimer(), this, Timeout.Infinite, Timeout.Infinite);
    }

    private void OnTimer()
    {
        lock (_gate)
        {
            if (_deadline == Timeout.Infinite)
            {
                return;
            }

            // Change cannot retract a queued tick. Only the current rental's deadline matters.
            var remaining = _deadline - NowMilliseconds;
            if (remaining > 0)
            {
                _ = _timer!.Change(remaining, Timeout.Infinite);
                return;
            }

            _deadline = Timeout.Infinite;
            _canceling = true;
        }

        try
        {
            Source.Cancel();
        }
        finally
        {
            lock (_gate)
            {
                _canceling = false;
                if (_timer is null)
                {
                    // Dispose cleared the timer while the cancellation callbacks were running.
                    Source.Dispose();
                }
            }
        }
    }

    public bool TryReset()
    {
        lock (_gate)
        {
            if (_canceling || Source.IsCancellationRequested)
            {
                return false;
            }

            _deadline = Timeout.Infinite;
            _ = _timer?.Change(Timeout.Infinite, Timeout.Infinite);
            return true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _deadline = Timeout.Infinite;
            _timer?.Dispose();
            _timer = null;
            if (!_canceling)
            {
                Source.Dispose();
            }
        }
    }
}

#endif