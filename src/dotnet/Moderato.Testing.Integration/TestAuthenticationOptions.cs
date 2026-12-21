using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace Moderato.Testing.Integration;

/// <summary>
/// The claim types the test scheme issues. Defaults match what the app reads from a real token; change them when the
/// app's authorization or tenant resolution reads other claim types.
/// </summary>
public sealed class TestAuthenticationOptions : AuthenticationSchemeOptions
{
    /// <summary>
    /// The user ID claim; also the identity's name claim. Default <see cref="ClaimTypes.NameIdentifier"/> (a token's
    /// <c>sub</c>).
    /// </summary>
    public string UserIdClaimType { get; set; } = ClaimTypes.NameIdentifier;

    /// <summary>The tenant ID claim. Default <c>tenant_id</c>.</summary>
    public string TenantIdClaimType { get; set; } = "tenant_id";

    /// <summary>
    /// The permission claim, one per permission (permission = policy name). Default <c>permission</c>.
    /// </summary>
    public string PermissionClaimType { get; set; } = "permission";

    /// <summary>
    /// The role claim; also the identity's role claim, so <c>IsInRole</c> works. Default <see cref="ClaimTypes.Role"/>.
    /// </summary>
    public string RoleClaimType { get; set; } = ClaimTypes.Role;
}
