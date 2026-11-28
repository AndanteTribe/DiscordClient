using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace AndanteTribe.Api.Discord;

internal static class UnionJsonExtensions
{
    internal static bool TryGetProperty<T>(
        this Utf8JsonReader reader,
        ReadOnlySpan<byte> propertyName,
        JsonSerializerOptions options,
        [MaybeNullWhen(false)] out T value) where T : notnull
    {
        if (!TryGetPropertyCore(reader, propertyName, options, out value))
        {
            return false;
        }
        return value is null ? throw new JsonException($"Expected {typeof(T).Name} for property '{Encoding.UTF8.GetString(propertyName)}'.") : true;
    }

    internal static bool TryGetNullableProperty<T>(
        this Utf8JsonReader reader, ReadOnlySpan<byte> propertyName, JsonSerializerOptions options, out T? value) where T : struct
        => TryGetPropertyCore(reader, propertyName, options, out value);

    // Read the last matching property without advancing the caller's reader.
    private static bool TryGetPropertyCore<T>(
        Utf8JsonReader reader, ReadOnlySpan<byte> propertyName, JsonSerializerOptions options, out T? value)
    {
        value = default;
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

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
        if (propertyReader.TokenType == JsonTokenType.None)
        {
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
