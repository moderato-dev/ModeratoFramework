using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Context;

namespace Moderato.Authorization;

// ADR-0068: full rights within the tenant. A scope belongs to one tenant, so only the principal of this very scope
// passes: one of another tenant is refused, whatever the rule of the resource says.
internal sealed class SystemActorAuthorizationHandler(
    ICurrentUser? current
) : IAuthorizationHandler
{
    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        if (SystemActors.Find(context.User) is null)
            return Task.CompletedTask;

        if (!ReferenceEquals(current?.Principal, context.User))
        {
            context.Fail(new AuthorizationFailureReason(this, "A system actor of another scope or tenant."));
            return Task.CompletedTask;
        }

        foreach (var requirement in context.PendingRequirements.Where(IsIncluded).ToList())
            context.Succeed(requirement);

        return Task.CompletedTask;

        // A permission policy: managing tenants is not included.
        bool IsIncluded(IAuthorizationRequirement requirement) =>
            requirement is not ClaimsAuthorizationRequirement { AllowedValues: { } permissions }
            || permissions.Any(permission => context.User.HasPermission(permission));
    }
}
