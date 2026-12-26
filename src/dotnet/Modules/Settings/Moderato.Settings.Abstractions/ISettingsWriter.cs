using Moderato.Results;

namespace Moderato.Settings.Abstractions;

/// <summary>Changes the values, limits and locks of a module's settings while the app runs. Read the values with
/// <c>IOptionsSnapshot&lt;T&gt;</c>. Scoped; without the settings module every change is refused with
/// <see cref="SettingsErrors.NotChangeable"/>.</summary>
public interface ISettingsWriter
{
    /// <summary>Stores the changes in one layer, all or nothing, audited; the next request here reads them.</summary>
    /// <exception cref="UnauthorizedAccessException">The user lacks the module's permission for the layer.</exception>
    /// <exception cref="InvalidOperationException">The layer may not set one of the settings, or does not fit the
    /// scope: the tenant layer without a tenant, the platform layer inside one.</exception>
    Task<Result<ChangeSettingsError>> ChangeAsync<TSettings>(
        SettingLayer layer,
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new();

    /// <summary>How many tenants have a stored value that would no longer fit after this change of the platform.
    /// Stores nothing; needs the same permission as the change.</summary>
    Task<Result<int, ChangeSettingsError>> CountTenantsToCorrectAsync<TSettings>(
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new();
}
