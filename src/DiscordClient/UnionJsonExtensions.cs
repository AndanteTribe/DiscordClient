using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace AndanteTribe.Api.Discord;

internal static class UnionJsonExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static T GetProperty<T>(
        this scoped Utf8JsonReader reader,
        scoped ReadOnlySpan<byte> propertyName,
        JsonSerializerOptions options,
        string unionName) where T : notnull
    {
        if (!reader.TryGetProperty<T>(propertyName, options, out var value))
        {
            ThrowMissingProperty(propertyName, unionName);
        }
        return value;

        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ThrowMissingProperty(scoped ReadOnlySpan<byte> propertyName, string unionName) =>
            throw new JsonException($"Missing {unionName} property '{Encoding.UTF8.GetString(propertyName)}'.");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetProperty<T>(
        this scoped Utf8JsonReader reader,
        scoped ReadOnlySpan<byte> propertyName,
        JsonSerializerOptions options,
        [MaybeNullWhen(false)] out T value) where T : notnull
    {
        if (!TryGetPropertyCore(reader, propertyName, options, out value))
        {
            return false;
        }
        if (value is null)
        {
            ThrowNullProperty(propertyName);
        }
        return true;

        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ThrowNullProperty(scoped ReadOnlySpan<byte> propertyName) =>
            throw new JsonException($"Expected {typeof(T).Name} for property '{Encoding.UTF8.GetString(propertyName)}'.");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetNullableProperty<T>(
        this scoped Utf8JsonReader reader, scoped ReadOnlySpan<byte> propertyName, JsonSerializerOptions options, out T? value) where T : struct
        => TryGetPropertyCore(reader, propertyName, options, out value);

    private static bool TryGetPropertyCore<T>(scoped in Utf8JsonReader reader, scoped ReadOnlySpan<byte> propertyName, JsonSerializerOptions options, out T? value)
    {
        var propertyReader = reader.FindProperty(propertyName, options);
        if (propertyReader.TokenType == JsonTokenType.None)
        {
            value = default;
            return false;
        }

        try
        {
            value = JsonSerializer.Deserialize<T>(ref propertyReader, options);
        }
        catch (JsonException ex)
        {
            throw new JsonException($"Expected {typeof(T).Name} for property '{Encoding.UTF8.GetString(propertyName)}'.", ex);
        }
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Utf8JsonReader FindProperty(this scoped in Utf8JsonReader reader, scoped ReadOnlySpan<byte> propertyName, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            return default;
        }
        return FindPropertyCore(reader, propertyName, options);

        static Utf8JsonReader FindPropertyCore(Utf8JsonReader reader, scoped ReadOnlySpan<byte> propertyName, JsonSerializerOptions options)
        {
            var propertyReader = default(Utf8JsonReader);
            string? name = null;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var isMatch = reader.ValueTextEquals(propertyName)
                              || (options.PropertyNameCaseInsensitive
                                  && string.Equals(reader.GetString(), name ??= Encoding.UTF8.GetString(propertyName), StringComparison.OrdinalIgnoreCase));
                if (!reader.Read())
                {
                    throw new JsonException();
                }
                if (isMatch)
                {
                    propertyReader = reader;
                }
                if (!reader.TrySkip())
                {
                    throw new JsonException();
                }
            }
            return propertyReader;
        }
    }

    internal static void WriteUnion<TUnion>(this Utf8JsonWriter writer, TUnion union, JsonSerializerOptions options)
        where TUnion : struct, IUnion
    {
        var value = union.Value;
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            JsonSerializer.Serialize(writer, value, value.GetType(), options);
        }
    }
}
