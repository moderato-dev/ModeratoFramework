namespace Moderato.Auditing.Abstractions;

/// <summary>The audit keys of security events. The framework records the sign-ins and the role changes; the feature
/// (or app) that has keys, consent or suspended tenants records those.</summary>
public static class SecurityEventKeys
{
    /// <summary>A user signed in: <c>{scheme}</c>.</summary>
    public const string SignedIn = "audit.security.signed-in";

    /// <summary>A sign-in failed: <c>{scheme}</c>, <c>{reason}</c>.</summary>
    public const string SignInFailed = "audit.security.sign-in-failed";

    /// <summary>A user got or lost roles: <c>{added}</c>, <c>{removed}</c>, separated by commas.</summary>
    public const string RolesChanged = "audit.security.roles-changed";

    /// <summary>A key was created.</summary>
    public const string KeyCreated = "audit.security.key-created";

    /// <summary>A key was revoked.</summary>
    public const string KeyRevoked = "audit.security.key-revoked";

    /// <summary>A user gave an application access.</summary>
    public const string ConsentGiven = "audit.security.consent-given";

    /// <summary>A user took the access of an application away.</summary>
    public const string ConsentWithdrawn = "audit.security.consent-withdrawn";

    /// <summary>A tenant was suspended.</summary>
    public const string TenantSuspended = "audit.security.tenant-suspended";
}
