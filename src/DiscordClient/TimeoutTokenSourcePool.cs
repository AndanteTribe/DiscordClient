using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
#if NET6_0_OR_GREATER
using TimeoutSource = System.Threading.CancellationTokenSource;
#else
using TimeoutSource = AndanteTribe.DiscordClient.PooledTimeoutSource;
#endif

namespace AndanteTribe.DiscordClient;

internal static class TimeoutTokenSourcePool
{
    private static readonly ConcurrentBag<TimeoutSource> s_sources = new();

    public static TimeoutSource Rent()
        => s_sources.TryTake(out var source) ? source : new TimeoutSource();

    public static PooledScope Rent(out CancellationTokenSource source)
    {
        var rented = Rent();
#if NET6_0_OR_GREATER
        source = rented;
#else
        source = rented.Source;
#endif
        return new PooledScope(rented);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Return(TimeoutSource source)
    {
        if (!source.TryReset())
        {
            source.Dispose();
            return;
        }
        s_sources.Add(source);
    }

    // Use in a single using scope; disposing copies would return the same source twice.
    internal struct PooledScope(TimeoutSource source) : IDisposable
    {
        private TimeoutSource? _source = source;

        public readonly void CancelAfter(TimeSpan timeout) => _source!.CancelAfter(timeout);

        void IDisposable.Dispose()
        {
            if (Interlocked.Exchange(ref _source, null) is { } rented)
            {
                Return(rented);
            }
        }
    }
}
