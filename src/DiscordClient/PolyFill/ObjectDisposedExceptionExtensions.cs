#if !NET7_0_OR_GREATER

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace AndanteTribe.Api.Discord;

internal static class ObjectDisposedExceptionExtensions
{
    extension(ObjectDisposedException)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIf([DoesNotReturnIf(true)] bool condition, Type type)
        {
            if (condition)
            {
                ThrowDisposed(type);
            }

            [DoesNotReturn]
            [MethodImpl(MethodImplOptions.NoInlining)]
            static void ThrowDisposed(Type type) => throw new ObjectDisposedException(type?.FullName);
        }
    }
}

#endif