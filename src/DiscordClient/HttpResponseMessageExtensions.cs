using System.Net;
using System.Runtime.CompilerServices;

namespace AndanteTribe.DiscordClient;

internal static class HttpResponseMessageExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsRetryStatusCode(this HttpResponseMessage response)
    {
        return response.StatusCode is
            HttpStatusCode.RequestTimeout
            or HttpStatusCode.Conflict
            or HttpStatusCode.TooManyRequests
            or >= (HttpStatusCode)500 and <= (HttpStatusCode)599;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TimeSpan GetRetryDelay(this HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.TooManyRequests || response.Headers.RetryAfter is not { } retryAfter)
        {
            return TimeSpan.Zero;
        }

        var delay = retryAfter.Delta ?? retryAfter.Date - (response.Headers.Date ?? DateTimeOffset.UtcNow) ?? TimeSpan.Zero;
        return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
    }
}
