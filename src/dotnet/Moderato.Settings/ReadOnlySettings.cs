using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

internal sealed class ReadOnlySettings : ISettingsWriter
{
    public Task<Result<ChangeSettingsError>> ChangeAsync<TSettings>(
        SettingLayer layer,
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new() =>
        Task.FromResult<Result<ChangeSettingsError>>(new ChangeSettingsError(new SettingsErrors.NotChangeable()));

    public Task<Result<int, ChangeSettingsError>> CountTenantsToCorrectAsync<TSettings>(
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new() =>
        Task.FromResult<Result<int, ChangeSettingsError>>(new ChangeSettingsError(new SettingsErrors.NotChangeable()));
}
