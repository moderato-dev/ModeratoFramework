using Microsoft.Extensions.Primitives;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

/// <summary>The stored values and limits of the layers an admin changes while the app runs. The settings module
/// registers it (singleton); without it, settings come from code and configuration. Options are read synchronously:
/// answer from memory.</summary>
public interface ISettingValueSource
{
    /// <summary>The scope of the platform layer: the whole installation.</summary>
    public const string PlatformScope = "";

    /// <summary>The stored JSON value, or <see langword="null"/> when the layer has none of its own.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="scope"><see cref="PlatformScope"/>, or the tenant ID for the tenant layer.</param>
    /// <param name="key"><see cref="SettingDefinition.Key"/>.</param>
    string? Find(SettingLayer layer, string scope, string key);

    /// <summary>The limit and lock the layer put on the setting, or <see langword="null"/>.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="scope"><see cref="PlatformScope"/>, or the tenant ID for the tenant layer.</param>
    /// <param name="key"><see cref="SettingDefinition.Key"/>.</param>
    StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key);

    /// <summary>Signals that values or limits changed: every settings class is then built again when next
    /// read.</summary>
    IChangeToken GetReloadToken();
}
