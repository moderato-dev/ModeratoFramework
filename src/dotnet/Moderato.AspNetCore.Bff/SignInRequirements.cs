using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// Which requirements count for a user and a request: those of the app, the platform and the tenant together.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class SignInRequirements(
    IOptions<SignInRequirementOptions> options,
    IOptionsMonitor<SignInRequirementSettings> settings,
    IOptions<PermissionOptions> permissions
)
{
    public bool CanTenantsRequireMore => options.Value.CanTenantsRequireMore;

    // The roles with a second step that this tenant cannot take away.
    public IReadOnlySet<string> SecondStepRolesAbove(TenantId? tenant)
    {
        var roles = options.Value.Roles.Where(rule => rule.Requirement.HasSecondStep).Select(rule => rule.Role);
        return (tenant is null ? roles : roles.Concat(settings.CurrentValue.SecondStepRoles))
            .ToHashSet(StringComparer.Ordinal);
    }

    public IReadOnlySet<string> SecondStepRoles(TenantId? tenant) =>
        SecondStepRolesAbove(tenant).Concat(SettingsOf(tenant).SecondStepRoles).ToHashSet(StringComparer.Ordinal);

    public IEnumerable<SignInRequirement> OfRoles(IReadOnlyCollection<string> roles, TenantId? tenant)
    {
        if (roles.Count == 0)
            return [];

        var ofApp = options.Value.Roles.Where(rule => roles.Contains(rule.Role)).Select(rule => rule.Requirement);
        return CanTenantsRequireMore && roles.Any(SecondStepRoles(tenant).Contains)
            ? ofApp.Append(SignInRequirement.SecondStep)
            : ofApp;
    }

    public async Task<IReadOnlyList<SignInRequirement>> OfRequestAsync(
        HttpContext context,
        Endpoint endpoint,
        IAuthorizationPolicyProvider policies)
    {
        var user = context.User;
        string[] roles = [.. user.FindAll(BffDefaults.RoleClaimType).Select(claim => claim.Value)];
        var found = new List<SignInRequirement>(endpoint.Metadata.GetOrderedMetadata<SignInRequirement>());
        found.AddRange(OfRoles(roles, SessionTenants.TenantOf(context, user)));
        if (options.Value.Permissions.Count > 0
            && await AuthorizationPolicy.CombineAsync(
                policies,
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
                endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>()) is { } policy)
        {
            foreach (var requirement in policy.Requirements.OfType<IPermissionsRequirement>())
                found.AddRange(OfPermissions(user, requirement.Permissions));
        }

        return found;
    }

    // One of the permissions is enough: a user who holds another one, without a requirement, uses that.
    public IReadOnlyList<SignInRequirement> OfPermissions(ClaimsPrincipal user, IReadOnlyList<string> anyOf)
    {
        var held = anyOf.Where(permission => user.HasPermission(permission, permissions.Value.ClaimType)).ToList();
        var used = held.Count == 0 ? anyOf : held;
        return used.All(permission => options.Value.Permissions.Exists(rule => rule.Permission == permission))
            ? [.. options.Value.Permissions.Where(rule => used.Contains(rule.Permission)).Select(
                rule => rule.Requirement)]
            : [];
    }

    private SignInRequirementSettings SettingsOf(TenantId? tenant) =>
        tenant is { } id ? settings.Get(id.ToString()) : settings.CurrentValue;
}

// A tool of an AI client has no endpoint of its own: its permission is checked here. An access token meets no
// requirement; a session is asked for the extra step by the middleware. That also answers for the endpoint itself:
// UseAuthorization comes before it, and a refusal there would be a 403 without the reason.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class AccessTokenRequirementHandler(
    SignInRequirements requirements
) : IAuthorizationHandler
{
    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        if (context.User.Identity?.IsAuthenticated != true
            || SignInProof.IsSession(context.User)
            || SystemActors.Find(context.User) is not null
            || context.Resource is HttpContext http && http.Features.Get<CheckedSignIn>() is null)
            return Task.CompletedTask;

        if (context.Requirements.OfType<IPermissionsRequirement>()
            .Any(requirement => requirements.OfPermissions(context.User, requirement.Permissions).Count > 0))
        {
            context.Fail(new SignInInAppRequiredReason(this, BffProblemCodes.SignInInAppRequired));
        }

        return Task.CompletedTask;
    }
}
