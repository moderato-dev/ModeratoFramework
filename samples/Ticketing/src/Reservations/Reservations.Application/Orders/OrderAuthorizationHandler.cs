using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moderato.Authorization;
using Reservations.Application.Contracts;
using Reservations.Domain.Orders;

namespace Reservations.Application.Orders;

/// <summary>
/// An order is its customer's: they read and change it. The back office (<c>orders.manage</c>) reads and changes every order,
/// a reader (<c>reservations.read</c>) reads every order. Anyone else: the handler answers not found.
/// Permissions do not travel: in a message or job only the owner rule allows (#221).
/// </summary>
public sealed class OrderAuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    /// <summary>Whether <paramref name="user"/> sees every order of the tenant (the back office or a reader).</summary>
    /// <param name="user">The principal.</param>
    /// <returns><see langword="true"/> with <c>orders.manage</c> or <c>reservations.read</c>.</returns>
    public static bool CanReadEveryOrder(ClaimsPrincipal user) =>
        user.HasPermission(ReservationsPermissions.OrdersManage) || user.HasPermission(ReservationsPermissions.Read);

    /// <inheritdoc />
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Order resource)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);
        ArgumentNullException.ThrowIfNull(resource);

        var isOwner = string.Equals(context.User.FindUserId(), resource.CustomerId, StringComparison.Ordinal);
        var isAllowed = requirement == OrderOperations.Read ? isOwner || CanReadEveryOrder(context.User)
            : requirement == OrderOperations.Change && (isOwner || context.User.HasPermission(ReservationsPermissions.OrdersManage));
        if (isAllowed)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
