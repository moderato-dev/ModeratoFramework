using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Infrastructure;

internal sealed class SettingValueRow
{
    public required SettingLayer Layer { get; init; }

    public required string Scope { get; init; }

    public required string Key { get; init; }

    public required string Value { get; set; }
}

internal sealed class SettingLimitRow
{
    public required SettingLayer Layer { get; init; }

    public required string Scope { get; init; }

    public required string Key { get; init; }

    public string? Limit { get; set; }

    public bool IsLocked { get; set; }
}

internal sealed class SettingsRevisionRow
{
    public const byte SingleId = 1;

    public byte Id { get; init; }

    public long Revision { get; init; }
}
