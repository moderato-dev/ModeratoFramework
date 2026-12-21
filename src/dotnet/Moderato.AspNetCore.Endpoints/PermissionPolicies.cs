using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Adds a policy per declared permission, unless the app defined one with that name.</summary>
internal sealed class PermissionPolicies(
    IOptions<PermissionOptions> permissions
) : IConfigureOptions<AuthorizationOptions>
{
    public void Configure(AuthorizationOptions options)
    {
        var declared = permissions.Value;
        foreach (var permission in declared.Permissions)
        {
            if (options.GetPolicy(permission) is null)
                options.AddPolicy(
                    permission,
                    policy => policy.RequireAuthenticatedUser().RequireClaim(declared.ClaimType, permission));
        }
    }
}
