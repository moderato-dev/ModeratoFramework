namespace Moderato.Settings.Abstractions;

/// <summary>What happens to the stored values that a tighter limit no longer allows.</summary>
public enum SettingCorrection
{
    /// <summary>The value becomes the nearest allowed one: numbers and durations with a range only.</summary>
    Nearest = 0,

    /// <summary>The value is removed: the setting follows the layers above again.</summary>
    Reset = 1,
}
