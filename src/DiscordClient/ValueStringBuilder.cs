using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace AndanteTribe.Api.Discord;

[InterpolatedStringHandler]
internal ref partial struct ValueStringBuilder(Span<char> initialBuffer)
{
    private Span<char> _buffer = initialBuffer;
    private char[]? _rentedBuffer;
    private int _length;

    public readonly int Length => _length;

    public ValueStringBuilder(int literalLength, int formattedCount, Span<char> initialBuffer)
        : this(initialBuffer)
    {
    }

    public static ValueStringBuilder Create(
        Span<char> initialBuffer,
        [InterpolatedStringHandlerArgument(nameof(initialBuffer))] ValueStringBuilder handler) => handler;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendLiteral(scoped ReadOnlySpan<char> value) => Append(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendFormatted(scoped ReadOnlySpan<char> value) => Append(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AppendFormatted(int value) => Append(value);

    public void Append(char value)
    {
        if (_length == _buffer.Length)
        {
            Grow(1);
        }
        _buffer[_length++] = value;
    }

    public void Append(scoped ReadOnlySpan<char> value)
    {
        if (value.Length > _buffer.Length - _length)
        {
            Grow(value.Length);
        }
        value.CopyTo(_buffer[_length..]);
        _length += value.Length;
    }

    public void Append(bool value) => Append(value ? "true" : "false");

    public void Append(int value)
    {
        const int maxInt32Length = 11; // -2147483648
        int written;
        while (!value.TryFormat(_buffer[_length..], out written, provider: CultureInfo.InvariantCulture))
        {
            Grow(maxInt32Length);
        }
        _length += written;
    }

    public void Append(DateTimeOffset value)
    {
        const int roundTripLength = 33; // yyyy-MM-ddTHH:mm:ss.fffffffzzz
        if (roundTripLength > _buffer.Length - _length)
        {
            Grow(roundTripLength);
        }
        value.TryFormat(_buffer[_length..], out var written, "O", CultureInfo.InvariantCulture);
        _length += written;
    }

    public override readonly string ToString() => new(_buffer[.._length]);

    public void Dispose()
    {
        var rented = _rentedBuffer;
        this = default;
        if (rented != null)
        {
            ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int sizeHint)
    {
        var required = checked(_length + sizeHint);
        var capacity = Math.Max(required, Math.Min(2L * _buffer.Length, int.MaxValue));
        var rented = ArrayPool<char>.Shared.Rent((int)capacity);
        _buffer[.._length].CopyTo(rented);
        var previous = _rentedBuffer;
        _buffer = rented;
        _rentedBuffer = rented;
        if (previous != null)
        {
            ArrayPool<char>.Shared.Return(previous, clearArray: true);
        }
    }
}