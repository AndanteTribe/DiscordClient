#if !NET8_0_OR_GREATER

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AndanteTribe.Api.Discord;

internal static class ArgumentExceptionExtensions
{
    extension(ArgumentException)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNullOrWhiteSpace(
            [NotNull] string? argument, [CallerArgumentExpression(nameof(argument))] string? paramName = null)
        {
            if (argument is null)
            {
                ThrowNull(paramName);
            }
            if (string.IsNullOrWhiteSpace(argument))
            {
                ThrowWhiteSpace(paramName);
            }

            [DoesNotReturn]
            [MethodImpl(MethodImplOptions.NoInlining)]
            static void ThrowNull(string? paramName) => throw new ArgumentNullException(paramName);

            [DoesNotReturn]
            [MethodImpl(MethodImplOptions.NoInlining)]
            static void ThrowWhiteSpace(string? paramName) =>
                throw new ArgumentException("The value cannot be empty or whitespace.", paramName);
        }
    }
}

#endif