using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AndanteTribe.Api.Discord;

internal static class ArgumentNullExceptionExtensions
{
    extension(ArgumentNullException)
    {
#if !NET6_0_OR_GREATER
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNull(
            [NotNull] object? argument, [CallerArgumentExpression(nameof(argument))] string? paramName = null)
        {
            if (argument is null)
            {
                ThrowNull(paramName);
            }
        }
#endif

        // Generated API parameters can be value types (including unions). Avoid an object conversion.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNullArgument<T>([NotNull] T argument, string paramName)
        {
            if (argument is null)
            {
                ThrowNull(paramName);
            }
        }
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowNull(string? paramName) => throw new ArgumentNullException(paramName);
}
