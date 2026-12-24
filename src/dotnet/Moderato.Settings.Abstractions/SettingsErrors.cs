using Moderato.Results;

namespace Moderato.Settings.Abstractions;

/// <summary>Why settings were not changed.</summary>
public static class SettingsErrors
{
    /// <summary>The settings class refuses the new values (its <c>IValidateOptions&lt;T&gt;</c>).</summary>
    /// <param name="Reason">What the validation reported, for logs and developers.</param>
    public sealed record Invalid(string Reason) : InvalidError("settings.invalid");

    /// <summary>This app has no settings module: the values come from code and configuration only.</summary>
    public sealed record NotChangeable() : StateConflictError("settings.not-changeable");
}

/// <summary>The expected failures of <see cref="ISettingsWriter"/>.</summary>
public union ChangeSettingsError(SettingsErrors.Invalid, SettingsErrors.NotChangeable);
