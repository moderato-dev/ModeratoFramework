using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Authorization;
using Payments.Application.Contracts;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

public sealed class PaymentAuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, Payment>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Payment resource)
    {
        var isAllowed = requirement == PaymentOperations.Read
            && (context.User.HasPermission(PaymentsPermissions.Read)
                || string.Equals(context.User.FindUserId(), resource.CustomerId, StringComparison.Ordinal));
        if (isAllowed)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
