using System.Runtime.CompilerServices;

namespace AndanteTribe.Api.Discord;

internal static class ValueTaskExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ValueTask AsValueTask<T>(this ValueTask<T> task)
    {
        if (task.IsCompletedSuccessfully)
        {
            task.GetAwaiter().GetResult();
            return default;
        }

        // SendCoreAsync uses the default async builder, so AsTask reuses its backing Task on this path.
        // For other callers, AsTask can allocate if the ValueTask is backed by an IValueTaskSource<T>.
        return new ValueTask(task.AsTask());
    }
}