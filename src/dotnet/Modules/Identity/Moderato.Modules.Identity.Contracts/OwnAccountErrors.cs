using Moderato.Results;

namespace Moderato.Modules.Identity.Contracts;

/// <summary>The name is empty or too long.</summary>
public sealed record InvalidProfileNameError() : InvalidError("identity.profile-name-invalid");

/// <summary>The identity provider decides about the name.</summary>
public sealed record ProfileNameReadOnlyError() : RuleViolationError("identity.profile-name-read-only");

/// <summary>The app does not have this language.</summary>
/// <param name="Language">The language.</param>
public sealed record UnknownLanguageError(string Language) : InvalidError("identity.language-unknown");

/// <summary>There is no such IANA time zone.</summary>
/// <param name="TimeZone">The time zone.</param>
public sealed record UnknownTimeZoneError(string TimeZone) : InvalidError("identity.time-zone-unknown");

/// <summary>A field of the app is unknown, too long, or empty while it is required.</summary>
/// <param name="Key">The key of the field.</param>
public sealed record InvalidProfileFieldError(string Key) : InvalidError("identity.profile-field-invalid");

/// <summary>This user signs in without a password.</summary>
public sealed record NoPasswordError() : RuleViolationError("identity.no-password");

/// <summary>The current password is wrong.</summary>
public sealed record WrongPasswordError() : InvalidError("identity.password-wrong");

/// <summary>Too many wrong passwords: the account does not accept one for a while.</summary>
public sealed record PasswordLockedOutError() : RuleViolationError("identity.password-locked-out");

/// <summary>The new password is the current one.</summary>
public sealed record UnchangedPasswordError() : InvalidError("identity.password-unchanged");

/// <summary>The new password does not follow the rules.</summary>
/// <param name="Reason">What is wrong, as ASP.NET Core Identity's <c>IdentityErrorDescriber</c> says it.</param>
public sealed record NewPasswordRefusedError(string Reason) : InvalidError("identity.new-password-refused")
{
    /// <summary>The codes of the broken rules (<c>PasswordTooShort</c>), for a page with its own texts.</summary>
    public IReadOnlyList<string> Rules { get; init; } = [];
}
