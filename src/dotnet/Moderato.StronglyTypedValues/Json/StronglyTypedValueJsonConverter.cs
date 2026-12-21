using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Moderato.StronglyTypedValues.Json;

/// <summary>
/// Serializes a strongly typed value as its raw value: <see cref="int"/>, <see cref="long"/> and <see cref="decimal"/>
/// as JSON numbers, <see cref="Guid"/>, <see cref="string"/> and <see cref="DateOnly"/> (<c>yyyy-MM-dd</c>) as JSON
/// strings; other value types as their invariant text. Also works
/// for dictionary keys. No reflection: safe for trimming and Native AOT. The generator derives a closed converter per
/// type and puts it on the type as <c>[JsonConverter]</c>, so every serializer uses it without registration.
/// </summary>
/// <typeparam name="TSelf">The strongly typed value.</typeparam>
/// <typeparam name="TValue">Its underlying value type.</typeparam>
public abstract class StronglyTypedValueJsonConverter<TSelf, TValue> : JsonConverter<TSelf>
    where TSelf : struct, IStronglyTypedValue<TSelf, TValue>
    where TValue : notnull
{
    /// <inheritdoc/>
    public override TSelf Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // typeof checks are constants per instantiation: the JIT keeps one branch and removes the boxing.
        if (typeof(TValue) == typeof(long))
        {
            return Wrap((TValue)(object)reader.GetInt64());
        }

        if (typeof(TValue) == typeof(int))
        {
            return Wrap((TValue)(object)reader.GetInt32());
        }

        if (typeof(TValue) == typeof(decimal))
        {
            return Wrap((TValue)(object)reader.GetDecimal());
        }

        if (typeof(TValue) == typeof(Guid))
        {
            return Wrap((TValue)(object)reader.GetGuid());
        }

        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (text is null)
        {
            throw new JsonException($"Expected a JSON string for {typeof(TSelf).Name}.");
        }

        if (typeof(TValue) == typeof(DateOnly))
        {
            return DateOnly.TryParseExact(
                text,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date)
                ? Wrap((TValue)(object)date)
                : throw new JsonException($"Expected a yyyy-MM-dd date for {typeof(TSelf).Name}.");
        }

        return typeof(TValue) == typeof(string) ? Wrap((TValue)(object)text) : Parse(text);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, TSelf value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (typeof(TValue) == typeof(long))
        {
            writer.WriteNumberValue((long)(object)value.Value);
        }
        else if (typeof(TValue) == typeof(int))
        {
            writer.WriteNumberValue((int)(object)value.Value);
        }
        else if (typeof(TValue) == typeof(decimal))
        {
            writer.WriteNumberValue((decimal)(object)value.Value);
        }
        else if (typeof(TValue) == typeof(Guid))
        {
            writer.WriteStringValue((Guid)(object)value.Value);
        }
        else
        {
            writer.WriteStringValue(value.ToString() ?? string.Empty);
        }
    }

    /// <inheritdoc/>
    public override TSelf ReadAsPropertyName(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options) =>
        Parse(reader.GetString() ?? string.Empty);

    /// <inheritdoc/>
    public override void WriteAsPropertyName(Utf8JsonWriter writer, TSelf value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WritePropertyName(value.ToString() ?? string.Empty);
    }

    /// <summary>
    /// Turns a read raw value into the type: <c>From</c> for an ID; a value object validates and throws a
    /// <see cref="JsonException"/> when the value is invalid.
    /// </summary>
    /// <param name="value">The raw value from JSON.</param>
    /// <returns>The strongly typed value.</returns>
    protected virtual TSelf Wrap(TValue value) => TSelf.From(value);

    /// <summary>Parses text (a non-string value written as text, a dictionary key) with <c>TryParse</c>.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The strongly typed value.</returns>
    protected virtual TSelf Parse(string text) =>
        TSelf.TryParse(text, CultureInfo.InvariantCulture, out var result)
            ? result
            : throw new JsonException($"The value is not a valid {typeof(TSelf).Name}.");
}
