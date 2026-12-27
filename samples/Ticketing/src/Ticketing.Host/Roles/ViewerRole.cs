using Catalog.Application.Contracts;
using Moderato.AspNetCore.Identity;
using Reservations.Application.Contracts;

namespace Ticketing.Host.Roles;

public sealed class ViewerRole : IStaticRole
{
    public static string Name => "viewer";

    public static RoleLevels Levels => RoleLevels.Tenant;

    public static IEnumerable<string> Permissions =>
    [
        CatalogPermissions.Read,
        ReservationsPermissions.OrdersPlace,
    ];
}
