using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

/// <summary>What to store for a checked change, by <see cref="SettingDefinition.Key"/>; <see langword="null"/> removes
/// the layer's own value, or its limit and lock.</summary>
/// <param name="Values">The changed values, as JSON.</param>
/// <param name="Secrets">The changed secrets, by <see cref="SettingDefinition.SecretNameIn"/>, for the secret store;
/// <see cref="Values"/> has their new version.</param>
/// <param name="Limits">The changed limits and locks.</param>
/// <param name="Corrections">What to do with the values of later layers that no longer fit.</param>
public sealed record SettingsUpdate(
    IReadOnlyDictionary<string, string?> Values,
    IReadOnlyDictionary<string, SecretValue?> Secrets,
    IReadOnlyDictionary<string, StoredSettingLimit?> Limits,
    IReadOnlyDictionary<string, SettingCorrection> Corrections
)
{
    /// <summary>Whether there is nothing to store.</summary>
    public bool IsEmpty => Values.Count == 0 && Limits.Count == 0 && Corrections.Count == 0;
}
