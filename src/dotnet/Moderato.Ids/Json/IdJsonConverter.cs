using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Moderato.Ids.Json;

/// <summary>
/// Serializes an ID as its raw value: <see cref="int"/> and <see cref="long"/> as JSON numbers, <see cref="Guid"/> and
/// <see cref="string"/> as JSON strings; other value types as their invariant text. Also works for dictionary keys.
/// No reflection: safe for trimming and Native AOT. Register all IDs at once with
/// <see cref="IdJsonConverterCollectionExtensions.AddStronglyTypedIds"/>.
/// </summary>
/// <typeparam name="TId">The ID type.</typeparam>
/// <typeparam name="TValue">Its underlying value type.</typeparam>
public sealed class IdJsonConverter<TId, TValue> : JsonConverter<TId>
    where TId : struct, IId<TId, TValue>
    where TValue : notnull
{
    /// <inheritdoc/>
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // typeof checks are constants per instantiation: the JIT keeps one branch and removes the boxing.
        if (typeof(TValue) == typeof(long))
        {
            return TId.From((TValue)(object)reader.GetInt64());
        }

        if (typeof(TValue) == typeof(int))
        {
            return TId.From((TValue)(object)reader.GetInt32());
        }

        if (typeof(TValue) == typeof(Guid))
        {
            return TId.From((TValue)(object)reader.GetGuid());
        }

        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        if (text is null)
        {
            throw new JsonException($"Expected a JSON string for {typeof(TId).Name}.");
        }

        return typeof(TValue) == typeof(string) ? TId.From((TValue)(object)text) : Parse(text);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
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
    public override TId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Parse(reader.GetString() ?? string.Empty);

    /// <inheritdoc/>
    public override void WriteAsPropertyName(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WritePropertyName(value.ToString() ?? string.Empty);
    }

    private static TId Parse(string text) =>
        TId.TryParse(text, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new JsonException($"'{text}' is not a valid {typeof(TId).Name}.");
}
