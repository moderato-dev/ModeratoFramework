using System.Security.Claims;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Moderato.Context;

namespace Reservations.Api.Orders;

/// <summary>Who calls an order endpoint (<see cref="OrderAccess"/>): the object-level check is decided here, the handler applies it.</summary>
internal static class OrderCallers
{
    /// <summary>The caller may read every order (back office or reader).</summary>
    public static Task<OrderAccess> ReaderAsync(ICurrentUser user, ClaimsPrincipal principal, IAuthorizationService authorization) =>
        AccessAsync(user, principal, authorization, ReservationsPermissions.OrdersManage, ReservationsPermissions.Read);

    /// <summary>The caller may change every order (back office).</summary>
    public static Task<OrderAccess> ManagerAsync(ICurrentUser user, ClaimsPrincipal principal, IAuthorizationService authorization) =>
        AccessAsync(user, principal, authorization, ReservationsPermissions.OrdersManage);

    private static async Task<OrderAccess> AccessAsync(
        ICurrentUser user, ClaimsPrincipal principal, IAuthorizationService authorization, params string[] everyOrderPermissions)
    {
        foreach (var permission in everyOrderPermissions)
        {
            if ((await authorization.AuthorizeAsync(principal, permission)).Succeeded) return new OrderAccess(user.UserId, CanAccessEveryOrder: true);
        }

        return new OrderAccess(user.UserId, CanAccessEveryOrder: false);
    }
}
