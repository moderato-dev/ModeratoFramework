using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal interface ISettingValueStore
{
    // The revision of the values in memory, brought up to date first: what a change is checked against.
    Task<long> RefreshAsync(CancellationToken cancellationToken);

    // After a save: a failure keeps the values in use, the next refresh tries again.
    Task TryRefreshAsync(CancellationToken cancellationToken);

    // From memory.
    IReadOnlyList<StoredSettingValue> FindAll(string key);

    // From memory: the limit of the platform.
    string? FindPlatformLimit(string key);

    // False, nothing saved: another change came in after `revision`. A save raises the revision by one.
    Task<bool> TrySaveAsync(
        long revision,
        SettingLayer layer,
        string scope,
        SettingsUpdate update,
        CancellationToken cancellationToken);
}

internal sealed record StoredSettingValue(
    SettingLayer Layer,
    string Scope,
    string Json
);
