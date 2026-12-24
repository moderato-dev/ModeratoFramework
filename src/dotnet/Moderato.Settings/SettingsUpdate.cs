namespace Moderato.Settings;

/// <summary>What to store for a checked change, by <see cref="SettingDefinition.Key"/>; <see langword="null"/> removes
/// the layer's own value, or its limit and lock.</summary>
/// <param name="Values">The changed values, as JSON.</param>
/// <param name="Limits">The changed limits and locks.</param>
public sealed record SettingsUpdate(
    IReadOnlyDictionary<string, string?> Values,
    IReadOnlyDictionary<string, StoredSettingLimit?> Limits
)
{
    /// <summary>Whether there is nothing to store.</summary>
    public bool IsEmpty => Values.Count == 0 && Limits.Count == 0;
}
