using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Endpoints;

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
                    policy => policy.RequireAuthenticatedUser().AddRequirements(
                        new PermissionRequirement(declared.ClaimType, permission)));
        }
    }
}
