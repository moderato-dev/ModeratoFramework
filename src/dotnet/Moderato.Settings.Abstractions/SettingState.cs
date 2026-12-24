namespace Moderato.Settings.Abstractions;

/// <summary>A setting as a screen shows it: the value in use, where it comes from and what may still change.</summary>
/// <typeparam name="TValue">The type of the setting.</typeparam>
public sealed class SettingState<TValue>
{
    /// <summary>The value in use, always within <see cref="Limit"/>.</summary>
    public required TValue Value { get; init; }

    /// <summary>The layer the value comes from.</summary>
    public required SettingLayer SetIn { get; init; }

    /// <summary>The layer that locked the setting, also when that is the layer of this scope; none: not
    /// locked.</summary>
    public required SettingLayer? LockedBy { get; init; }

    /// <summary>Whether this scope cannot change the setting because a layer above locked it: show it read-only with
    /// <see cref="LockedBy"/> as the reason.</summary>
    public required bool IsLocked { get; init; }

    /// <summary>What every layer up to this scope allows together.</summary>
    public required SettingLimit? Limit { get; init; }
}
