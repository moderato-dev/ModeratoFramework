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

    internal SettingDefinition(string key, PropertyInfo property, IReadOnlyList<SettingLayer> layers)
    {
        Key = key;
        _property = property;
        Layers = layers;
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

    /// <summary>The value as it is stored.</summary>
    /// <param name="value">A value of <see cref="ValueType"/>.</param>
    public string Write(object? value) => JsonSerializer.Serialize(value, ValueType, Json);

    /// <summary>Whether <paramref name="json"/> is a value of this setting: <see langword="false"/> when the type
    /// changed since it was stored.</summary>
    public bool CanRead(string json) => TryRead(json, out _);

    internal void SetValue(object settings, object? value) => _property.SetValue(settings, value);

    internal void SetStored(object settings, string json)
    {
        if (TryRead(json, out var value))
            SetValue(settings, value);
    }

    private bool TryRead(string json, out object? value)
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

    private bool IsRequired =>
        new NullabilityInfoContext().Create(_property).WriteState == NullabilityState.NotNull;
}
