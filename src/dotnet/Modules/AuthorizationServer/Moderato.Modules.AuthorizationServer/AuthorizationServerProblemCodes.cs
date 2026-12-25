namespace Moderato.Modules.AuthorizationServer;

/// <summary>The <c>code</c> of the problems the consent step answers (RFC 9457).</summary>
public static class AuthorizationServerProblemCodes
{
    /// <summary>400: the user allowed the application without one permission group.</summary>
    public const string PermissionGroupRequired = "authorization-server.permission-group-required";

    /// <summary>400: the user named a tenant the app does not have, or a suspended one.</summary>
    public const string TenantNotFound = "authorization-server.tenant-not-found";
}
