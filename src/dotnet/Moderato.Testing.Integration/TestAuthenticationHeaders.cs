namespace Moderato.Testing.Integration;

/// <summary>
/// The request headers the test client sets and the test scheme reads. Multiple values: comma-separated.
/// </summary>
public static class TestAuthenticationHeaders
{
    /// <summary>The user ID; without it the request is anonymous.</summary>
    public const string UserId = "Moderato-Test-User-Id";

    /// <summary>The tenant ID of the user.</summary>
    public const string TenantId = "Moderato-Test-Tenant-Id";

    /// <summary>The permissions (= policy names) of the user.</summary>
    public const string Permissions = "Moderato-Test-Permissions";

    /// <summary>The roles of the user.</summary>
    public const string Roles = "Moderato-Test-Roles";
}
