using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Moderato.Settings.Abstractions;

/// <summary>What a layer allows for a setting, in itself and in the layers after it: a range or a list of choices.
/// A setting with a limit always has a value: <see langword="null"/> never fits.</summary>
public sealed class SettingLimit
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Creates a limit; use <see cref="Range{TValue}(TValue, TValue)"/> or
    /// <see cref="OneOf{TValue}"/>.</summary>
    /// <param name="minimum">The lowest value; <see langword="null"/>: no own minimum.</param>
    /// <param name="maximum">The highest value; <see langword="null"/>: no own maximum.</param>
    /// <param name="choices">The allowed values; <see langword="null"/>: every value in the range.</param>
    public SettingLimit(object? minimum, object? maximum, IReadOnlyList<object>? choices)
    {
        Minimum = minimum;
        Maximum = maximum;
        Choices = choices;
    }

    /// <summary>The lowest value, of the setting's type.</summary>
    public object? Minimum { get; }

    /// <summary>The highest value, of the setting's type.</summary>
    public object? Maximum { get; }

    /// <summary>The allowed values; for a list setting the allowed items.</summary>
    public IReadOnlyList<object>? Choices { get; }

    /// <summary>A range, ends included, for a number or a <see cref="TimeSpan"/>.</summary>
    /// <param name="minimum">The lowest value.</param>
    /// <param name="maximum">The highest value.</param>
    public static SettingLimit Range<TValue>(TValue minimum, TValue maximum)
        where TValue : struct, IComparable<TValue> => new(minimum, maximum, choices: null);

    /// <summary>A range, ends included, for a number or a <see cref="TimeSpan"/>; an end that is
    /// <see langword="null"/> follows the layers above.</summary>
    /// <param name="minimum">The lowest value.</param>
    /// <param name="maximum">The highest value.</param>
    public static SettingLimit Range<TValue>(TValue? minimum, TValue? maximum)
        where TValue : struct, IComparable<TValue> => new(minimum, maximum, choices: null);

    /// <summary>A lowest value only.</summary>
    /// <param name="minimum">The lowest value.</param>
    public static SettingLimit AtLeast<TValue>(TValue minimum)
        where TValue : struct, IComparable<TValue> => new(minimum, maximum: null, choices: null);

    /// <summary>A highest value only.</summary>
    /// <param name="maximum">The highest value.</param>
    public static SettingLimit AtMost<TValue>(TValue maximum)
        where TValue : struct, IComparable<TValue> => new(minimum: null, maximum, choices: null);

    /// <summary>The allowed values; for a list setting the items it may hold.</summary>
    /// <param name="choices">At least one.</param>
    public static SettingLimit OneOf<TValue>(params IEnumerable<TValue> choices)
        where TValue : notnull => new(minimum: null, maximum: null, [.. choices.Cast<object>()]);

    /// <summary>The limit as it is stored.</summary>
    public string ToJson()
    {
        var json = new JsonObject();
        if (Minimum is not null)
            json["minimum"] = Node(Minimum);
        if (Maximum is not null)
            json["maximum"] = Node(Maximum);
        if (Choices is not null)
            json["choices"] = new JsonArray([.. Choices.Select(Node)]);
        return json.ToJsonString(Json);
    }

    /// <summary>For logs: <c>1 to 6</c>, <c>at most 6</c> or <c>BE, NL</c>.</summary>
    public override string ToString() => (Choices, Minimum, Maximum) switch
    {
        ({ } choices, _, _) => string.Join(", ", choices),
        (_, { } minimum, { } maximum) => FormattableString.Invariant($"{minimum} to {maximum}"),
        (_, { } minimum, null) => FormattableString.Invariant($"at least {minimum}"),
        (_, null, { } maximum) => FormattableString.Invariant($"at most {maximum}"),
        _ => "no limit",
    };

    private static JsonNode? Node(object value) => JsonSerializer.SerializeToNode(value, value.GetType(), Json);
}
