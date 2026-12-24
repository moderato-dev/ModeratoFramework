namespace Moderato.Settings;

/// <summary>The limit and the lock one layer put on a setting, as stored.</summary>
/// <param name="Limit"><c>SettingLimit.ToJson()</c>; <see langword="null"/>: only a lock.</param>
/// <param name="IsLocked">Whether the layers after this one cannot change the setting.</param>
public sealed record StoredSettingLimit(string? Limit, bool IsLocked);
