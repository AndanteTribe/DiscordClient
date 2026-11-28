using System.Text.Json;
using System.Text.Json.Serialization;

namespace AndanteTribe.Api.Discord;

/// <summary>
/// An update field. Its default value omits the field; assigning a value (including null) sends it.
/// </summary>
public readonly record struct Optional<T>
{
    /// <summary>
    /// Whether this field was supplied, including an explicitly supplied null.
    /// </summary>
    public bool HasValue { get; }

    /// <summary>
    /// The supplied value.
    /// </summary>
    public T Value { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="Optional{T}"/> with the supplied value.
    /// </summary>
    public Optional(T value) => (HasValue, Value) = (true, value);

    /// <summary>Supplies a field value.</summary>
    public static implicit operator Optional<T>(T value) => new(value);
}

internal sealed class OptionalJsonConverter<T> : JsonConverter<Optional<T>>
{
    public override Optional<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(JsonSerializer.Deserialize<T>(ref reader, options.GetTypeInfo<T>())!);

    public override void Write(Utf8JsonWriter writer, Optional<T> value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value.Value, options.GetTypeInfo<T>());
}