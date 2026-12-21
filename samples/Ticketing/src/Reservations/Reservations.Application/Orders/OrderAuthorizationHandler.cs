using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Authorization;
using Reservations.Application.Contracts;
using Reservations.Domain.Orders;

namespace Reservations.Application.Orders;

public sealed class OrderAuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    public static bool CanReadEveryOrder(ClaimsPrincipal user) =>
        user.HasPermission(ReservationsPermissions.OrdersManage) || user.HasPermission(ReservationsPermissions.Read);

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Order resource)
    {
        var isOwner = string.Equals(context.User.FindUserId(), resource.CustomerId, StringComparison.Ordinal);
        var isAllowed = requirement == OrderOperations.Read ? isOwner || CanReadEveryOrder(context.User)
            : requirement == OrderOperations.Change
                && (isOwner || context.User.HasPermission(ReservationsPermissions.OrdersManage));
        if (isAllowed)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
