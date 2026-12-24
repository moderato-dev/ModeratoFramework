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

    /// <summary>Whether it is a <see cref="SecretReference"/>: kept in the <see cref="ISecretStore"/>.</summary>
    public bool IsSecret => ValueType == typeof(SecretReference);

    /// <summary>The layers that may set it while the app runs; none: only code and configuration.</summary>
    public IReadOnlyList<SettingLayer> Layers { get; }

    /// <summary>The value as it is stored.</summary>
    /// <param name="value">A value of <see cref="ValueType"/>.</param>
    public string Write(object? value) => value is SecretReference secret
        ? JsonSerializer.Serialize(new StoredSecret(secret.Version), Json)
        : JsonSerializer.Serialize(value, ValueType, Json);

    /// <summary>Whether <paramref name="json"/> is a value of this setting: <see langword="false"/> when the type
    /// changed since it was stored.</summary>
    public bool CanRead(string json) => TryRead(json, secretName: string.Empty, out _);

    /// <summary>The name of this secret in the <see cref="ISecretStore"/>.</summary>
    /// <param name="layer">The layer that sets it.</param>
    /// <param name="scope"><see cref="ISettingValueSource.PlatformScope"/>, or the tenant ID.</param>
    public string SecretNameIn(SettingLayer layer, string scope) => string.IsNullOrEmpty(scope)
        ? $"{layer}/{Key}"
        : $"{layer}/{scope}/{Key}";

    internal void SetValue(object settings, object? value) => _property.SetValue(settings, value);

    internal void SetStored(object settings, string json, SettingLayer layer, string scope)
    {
        if (TryRead(json, SecretNameIn(layer, scope), out var value))
            SetValue(settings, value);
    }

    private bool TryRead(string json, string secretName, out object? value)
    {
        try
        {
            if (IsSecret)
            {
                var version = JsonSerializer.Deserialize<StoredSecret>(json, Json)?.Secret;
                value = version is null ? null : new SecretReference(secretName, version);
                return version is not null;
            }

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

    // An object, so a text setting that becomes a secret, or the other way round, does not read the other's value.
    private sealed record StoredSecret([property: JsonRequired] string Secret);
}
