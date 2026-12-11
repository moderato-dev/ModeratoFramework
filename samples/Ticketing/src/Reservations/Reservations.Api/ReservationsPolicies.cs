using Reservations.Application.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;

namespace Reservations.Api;

/// <summary>
/// Policies that accept any one of several permissions (a permission policy accepts exactly one; two
/// <c>RequireAuthorization</c> calls require both). The handler narrows further (an order: its owner, or the back office).
/// </summary>
public static class ReservationsPolicies
{
    /// <summary>Seat maps and single orders: customers, the back office and readers.</summary>
    public const string Browse = "reservations.browse";

    /// <summary>Changing an order (discount, checkout, cancel): its customer or the back office.</summary>
    public const string ChangeOrders = "reservations.orders.change";

    /// <summary>Finding orders: the back office and readers (every order) and customers (their own; the endpoint narrows).</summary>
    public const string FindOrders = "reservations.orders.find";

    /// <summary>Lists of discount codes: who manages them and readers.</summary>
    public const string ReadDiscountCodes = "reservations.discount-codes.read";

    /// <summary>Adds the policies above, on the permission claim type.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddReservationsPolicies(this IServiceCollection services)
    {
        var claimType = new PermissionOptions().ClaimType;
        services.AddAuthorizationBuilder()
            .AddPolicy(Browse, policy => policy.RequireClaim(claimType,
                ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage, ReservationsPermissions.Read))
            .AddPolicy(ChangeOrders, policy => policy.RequireClaim(claimType, ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage))
            .AddPolicy(FindOrders, policy => policy.RequireClaim(claimType, ReservationsPermissions.OrdersPlace, ReservationsPermissions.OrdersManage, ReservationsPermissions.Read))
            .AddPolicy(ReadDiscountCodes, policy => policy.RequireClaim(claimType, ReservationsPermissions.DiscountsManage, ReservationsPermissions.Read));
        return services;
    }
}
