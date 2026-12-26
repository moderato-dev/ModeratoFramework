namespace Moderato.Auditing.Abstractions;

/// <summary>The audit keys of security events. The framework records the sign-ins, sign-outs, role changes and
/// suspended tenants; the feature (or app) that has keys or consent records those.</summary>
public static class SecurityEventKeys
{
    /// <summary>A user signed in: <c>{scheme}</c>.</summary>
    public const string SignedIn = "audit.security.signed-in";

    /// <summary>A sign-in failed: <c>{scheme}</c>, <c>{reason}</c>.</summary>
    public const string SignInFailed = "audit.security.sign-in-failed";

    /// <summary>A user chose another password.</summary>
    public const string PasswordChanged = "audit.security.password-changed";

    /// <summary>A second step at the sign-in was turned on for an account.</summary>
    public const string TwoFactorTurnedOn = "audit.security.two-factor-turned-on";

    /// <summary>A user turned the second step off.</summary>
    public const string TwoFactorTurnedOff = "audit.security.two-factor-turned-off";

    /// <summary>The second step was reset after it was lost: <c>{way}</c> (<c>administrator</c>, <c>mail</c>,
    /// <c>phone</c>).</summary>
    public const string TwoFactorReset = "audit.security.two-factor-reset";

    /// <summary>A user made new recovery codes; the old ones stopped working.</summary>
    public const string RecoveryCodesCreated = "audit.security.recovery-codes-created";

    /// <summary>A user signed in with a recovery code: <c>{left}</c> are left.</summary>
    public const string RecoveryCodeUsed = "audit.security.recovery-code-used";

    /// <summary>A user added a passkey.</summary>
    public const string PasskeyAdded = "audit.security.passkey-added";

    /// <summary>A user removed a passkey.</summary>
    public const string PasskeyRemoved = "audit.security.passkey-removed";

    /// <summary>A user signed out: <c>{scheme}</c>.</summary>
    public const string SignedOut = "audit.security.signed-out";

    /// <summary>A user signed out of every tenant in this browser: <c>{scheme}</c>. Recorded once, in the tenant the
    /// user was in.</summary>
    public const string SignedOutEverywhere = "audit.security.signed-out-everywhere";

    /// <summary>A user ended own sessions, on this device or others: <c>{count}</c>.</summary>
    public const string SessionsEnded = "audit.security.sessions-ended";

    /// <summary>A user got or lost roles: <c>{added}</c>, <c>{removed}</c>, separated by commas.</summary>
    public const string RolesChanged = "audit.security.roles-changed";

    /// <summary>A key was created.</summary>
    public const string KeyCreated = "audit.security.key-created";

    /// <summary>A key was revoked.</summary>
    public const string KeyRevoked = "audit.security.key-revoked";

    /// <summary>A user gave an application access: <c>{application}</c> (its client id), <c>{groups}</c>, separated by
    /// spaces.</summary>
    public const string ConsentGiven = "audit.security.consent-given";

    /// <summary>A user took the access of an application away: <c>{application}</c>.</summary>
    public const string ConsentWithdrawn = "audit.security.consent-withdrawn";

    /// <summary>A tenant was suspended.</summary>
    public const string TenantSuspended = "audit.security.tenant-suspended";

    /// <summary>The suspension of a tenant was lifted.</summary>
    public const string TenantResumed = "audit.security.tenant-resumed";
}
