using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Infrastructure.Database;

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

internal sealed class SettingCorrectionRow
{
    public required string Id { get; init; }

    public required string Key { get; init; }

    public required SettingCorrection Correction { get; init; }

    public string? Limit { get; init; }

    public string? RequestedBy { get; init; }

    public required DateTimeOffset RequestedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }
}

internal sealed class SettingSecretRow
{
    public required string Name { get; init; }

    public required string ProtectedValue { get; set; }
}

internal sealed class SettingsRevisionRow
{
    public const byte SingleId = 1;

    public byte Id { get; init; }

    public long Revision { get; init; }
}
