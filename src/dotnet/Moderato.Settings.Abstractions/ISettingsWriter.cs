using Moderato.Results;

namespace Moderato.Settings.Abstractions;

/// <summary>Changes the settings of a module while the app runs. Read them with <c>IOptionsSnapshot&lt;T&gt;</c>.
/// Scoped; without the settings module every change is refused with <see cref="SettingsErrors.NotChangeable"/>.
/// </summary>
public interface ISettingsWriter
{
    /// <summary>Stores the changes in one layer, all or nothing: the whole installation
    /// (<see cref="SettingLayer.Platform"/>) or the tenant of this scope (<see cref="SettingLayer.Tenant"/>). Audited;
    /// the next request on this instance reads the new values.</summary>
    /// <exception cref="UnauthorizedAccessException">The current user lacks the module's permission for this
    /// layer.</exception>
    /// <exception cref="InvalidOperationException">The layer may not set one of the settings, or does not fit the
    /// scope: a tenant layer without a tenant, the platform layer inside a tenant.</exception>
    Task<Result<ChangeSettingsError>> ChangeAsync<TSettings>(
        SettingLayer layer,
        Action<SettingChanges<TSettings>> change,
        CancellationToken cancellationToken)
        where TSettings : class, new();
}
