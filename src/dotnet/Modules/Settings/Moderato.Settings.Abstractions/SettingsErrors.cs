using Moderato.Results;

namespace Moderato.Settings.Abstractions;

/// <summary>Why settings were not changed.</summary>
public static class SettingsErrors
{
    /// <summary>The settings class refuses the new values (its <c>IValidateOptions&lt;T&gt;</c>).</summary>
    /// <param name="Reason">What the validation reported, for logs and developers.</param>
    public sealed record Invalid(string Reason) : InvalidError("settings.invalid");

    /// <summary>A layer above locked the setting.</summary>
    /// <param name="Setting">The property of the settings class.</param>
    /// <param name="By">The layer that locked it.</param>
    public sealed record Locked(string Setting, SettingLayer By) : StateConflictError("settings.locked");

    /// <summary>The value is outside the limits of this layer or a layer above.</summary>
    /// <param name="Setting">The property of the settings class.</param>
    /// <param name="Limit">What is allowed.</param>
    public sealed record OutsideLimit(string Setting, SettingLimit Limit) : InvalidError("settings.outside-limit");

    /// <summary>The new limit allows more than a layer above: it can only be narrower.</summary>
    /// <param name="Setting">The property of the settings class.</param>
    /// <param name="Allowed">What the layers above allow.</param>
    public sealed record LimitWidened(string Setting, SettingLimit Allowed) : InvalidError("settings.limit-widened");

    /// <summary>Tenants have a value the new limit does not allow, and the change does not say what to do with
    /// it.</summary>
    /// <param name="Tenants">How many tenants.</param>
    public sealed record CorrectionRequired(int Tenants) : StateConflictError("settings.correction-required");

    /// <summary>This app has no settings module: the values come from code and configuration only.</summary>
    public sealed record NotChangeable() : StateConflictError("settings.not-changeable");
}

/// <summary>The expected failures of <see cref="ISettingsWriter"/>.</summary>
public union ChangeSettingsError(
    SettingsErrors.Invalid,
    SettingsErrors.Locked,
    SettingsErrors.OutsideLimit,
    SettingsErrors.LimitWidened,
    SettingsErrors.CorrectionRequired,
    SettingsErrors.NotChangeable
);
