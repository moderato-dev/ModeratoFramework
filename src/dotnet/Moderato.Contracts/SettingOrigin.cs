namespace Moderato.Contracts;

/// <summary>Why a setting has its value: who set it, and who locked it.</summary>
public sealed record SettingOrigin
{
    /// <summary>Who set the value in use.</summary>
    /// <example>Platform</example>
    public required SettingSource SetIn { get; init; }

    /// <summary>Who locked the setting, so this admin cannot change it; none: they can.</summary>
    /// <example>null</example>
    public required SettingSource? LockedBy { get; init; }
}
