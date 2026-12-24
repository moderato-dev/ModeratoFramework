namespace Moderato.Modules.Audit.Contracts;

/// <summary>The rights to read audit records that are not of one module. Every audited module has two of its own:
/// <c>&lt;module&gt;.audit.read-changes</c> (changes and the app's own events) and
/// <c>&lt;module&gt;.audit.read-views</c> (who looked at what).</summary>
public static class AuditPermissions
{
    /// <summary>The security events of the caller's tenant.</summary>
    public const string SecurityRead = "identity.audit.read-security";

    /// <summary>The security events of every tenant and of none; only for an app that adds this view.</summary>
    public const string PlatformSecurityRead = "identity.audit.read-platform-security";
}
