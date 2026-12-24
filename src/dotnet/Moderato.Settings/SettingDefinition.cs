using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

/// <summary>One setting as its module defines it in code.</summary>
public sealed class SettingDefinition
{
    /// <summary>The longest <see cref="Key"/>.</summary>
    public const int KeyMaxLength = 190;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PropertyInfo _property;

    internal SettingDefinition(
        string key,
        PropertyInfo property,
        IReadOnlyList<SettingLayer> layers,
        SettingLimit? limit)
    {
        Key = key;
        _property = property;
        Layers = layers;
        Limit = limit;
    }

    /// <summary>The configuration path, also the key of stored values: <c>Reservations:Orders:MaxTickets</c>. Stable
    /// once shipped.</summary>
    public string Key { get; }

    /// <summary>The property of the settings class.</summary>
    public string Property => _property.Name;

    /// <summary>The type of the value.</summary>
    public Type ValueType => _property.PropertyType;

    /// <summary>The layers that may set it while the app runs; none: only code and configuration.</summary>
    public IReadOnlyList<SettingLayer> Layers { get; }

    /// <summary>What the module allows in every layer, configuration included.</summary>
    public SettingLimit? Limit { get; }

    /// <summary>The value as it is stored.</summary>
    /// <param name="value">A value of <see cref="ValueType"/>.</param>
    public string Write(object? value) => JsonSerializer.Serialize(value, ValueType, Json);

    /// <summary>Whether <paramref name="json"/> is a value of this setting: <see langword="false"/> when the type
    /// changed since it was stored.</summary>
    public bool CanRead(string json) => TryRead(json, out _);

    /// <summary>Whether <paramref name="json"/> is a limit of this setting: <see langword="false"/> when the type
    /// changed since it was stored.</summary>
    public bool CanReadLimit(string json) => ReadLimit(json) is not null;

    /// <summary>Whether a stored value fits the limit in code and <paramref name="limits"/>.</summary>
    /// <param name="json">The stored value; one that cannot be read never fits.</param>
    /// <param name="limits">Stored limits, <c>SettingLimit.ToJson()</c>.</param>
    public bool Fits(string json, params IEnumerable<string?> limits) =>
        TryRead(json, out var value) && Combined(limits).Fits(value);

    /// <summary>The allowed value nearest to a stored one; <see langword="null"/>: it has none (choices, lists).
    /// </summary>
    /// <param name="json">The stored value.</param>
    /// <param name="limits">Stored limits, <c>SettingLimit.ToJson()</c>.</param>
    public string? NearestTo(string json, params IEnumerable<string?> limits) =>
        IsAmount && TryRead(json, out var value) && Combined(limits)?.NearestTo(value) is { } nearest
            ? Write(nearest)
            : null;

    // The type of a choice: the item of a list, else the value without its Nullable<>.
    internal Type ItemType =>
        SettingTypes.ElementTypeOf(ValueType)
        ?? Nullable.GetUnderlyingType(ValueType)
        ?? ValueType;

    // Only these have a nearest value.
    private bool IsAmount
    {
        get
        {
            var type = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
            return type == typeof(TimeSpan)
                || Array.Exists(
                    type.GetInterfaces(),
                    i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INumber<>)) && type != typeof(char);
        }
    }

    internal bool HasNearest(SettingLimit? limit) => IsAmount && limit is not { Choices: not null };

    internal object? GetValue(object settings) => _property.GetValue(settings);

    internal void SetValue(object settings, object? value) => _property.SetValue(settings, value);

    internal SettingLimit? ReadLimit(string? json)
    {
        if (json is null)
            return null;

        try
        {
            var stored = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, Json) ?? [];
            var limit = new SettingLimit(
                stored.TryGetValue("minimum", out var minimum) ? minimum.Deserialize(ItemType, Json) : null,
                stored.TryGetValue("maximum", out var maximum) ? maximum.Deserialize(ItemType, Json) : null,
                stored.TryGetValue("choices", out var choices)
                    ? [.. choices.EnumerateArray().Select(item => item.Deserialize(ItemType, Json)).OfType<object>()]
                    : null);
            return IsAmount || limit is { Minimum: null, Maximum: null } ? limit : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // A mistake in the code, not of the admin.
    internal void ThrowIfOtherType(SettingLimit limit)
    {
        var ends = new[] { limit.Minimum, limit.Maximum }.OfType<object>().ToList();
        if (ends.Count > 0 && !IsAmount)
        {
            throw new InvalidOperationException(
                $"'{Key}' is not a number or TimeSpan: limit it with SettingLimit.OneOf(...).");
        }

        if (ends.Concat(limit.Choices ?? []).FirstOrDefault(value => value.GetType() != ItemType) is { } other)
        {
            throw new InvalidOperationException(
                $"The limit of '{Key}' needs values of type {ItemType.Name}, not {other.GetType().Name}.");
        }
    }

    // Why the limit makes no sense on its own; null: it does.
    internal string? ProblemWith(SettingLimit limit)
    {
        if (limit is { Minimum: null, Maximum: null, Choices: null or { Count: 0 } })
            return $"The limit of '{Property}' needs a minimum, a maximum or choices.";

        return limit is { Minimum: { } minimum, Maximum: { } maximum }
            && Comparer.Default.Compare(minimum, maximum) > 0
                ? $"The minimum of '{Property}' is above its maximum."
                : null;
    }

    // The value in use when no layer has one that fits.
    internal object? Fallback(SettingLimit limit, object? value)
    {
        if (limit.Choices is not { } choices)
            return limit.Maximum ?? limit.Minimum;

        if (ItemType == (Nullable.GetUnderlyingType(ValueType) ?? ValueType))
            return choices[0];

        var allowed = value is null ? [] : SettingLimits.ItemsOf(value).Where(item => choices.Contains(item!));
        return JsonSerializer.Deserialize(JsonSerializer.Serialize(allowed, Json), ValueType, Json);
    }

    internal bool TryRead(string json, out object? value)
    {
        try
        {
            value = JsonSerializer.Deserialize(json, ValueType, Json);
            return value is not null || !IsRequired;
        }
        catch (JsonException)
        {
            value = null;
            return false;
        }
    }

    private SettingLimit? Combined(IEnumerable<string?> limits) =>
        limits.Aggregate(Limit, (limit, json) => limit.Narrow(ReadLimit(json)));

    private bool IsRequired =>
        new NullabilityInfoContext().Create(_property).WriteState == NullabilityState.NotNull;
}
