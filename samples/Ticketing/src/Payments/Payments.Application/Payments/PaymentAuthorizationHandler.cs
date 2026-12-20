using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Authorization;
using Payments.Application.Contracts;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

/// <summary>A payment is read by the order's customer or the back office (<c>payments.read</c>); anyone else: not found.</summary>
public sealed class PaymentAuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, Payment>
{
    /// <inheritdoc />
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Payment resource)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);
        ArgumentNullException.ThrowIfNull(resource);

        var isAllowed = requirement == PaymentOperations.Read
            && (context.User.HasPermission(PaymentsPermissions.Read)
                || string.Equals(context.User.FindUserId(), resource.CustomerId, StringComparison.Ordinal));
        if (isAllowed)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
