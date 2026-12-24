using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal interface ISettingValueStore
{
    // The revision of the values in memory, brought up to date first: what a change is checked against.
    Task<long> RefreshAsync(CancellationToken cancellationToken);

    // False, nothing saved: another change came in after `revision`.
    Task<bool> TrySaveAsync(
        long revision,
        SettingLayer layer,
        string scope,
        SettingsUpdate update,
        CancellationToken cancellationToken);
}
