namespace Reservations.Application.Contracts;

/// <summary>
/// The module's permissions: each is an authorization policy of the same name (<c>AddPermissions</c>) and a
/// <c>permission</c>
/// claim value, <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c>. Flat constants: nested public types trip CA1034.
/// </summary>
public static class ReservationsPermissions
{
    /// <summary>
    /// Customers: see seat maps, hold seats, and read, discount, check out and cancel their own orders.
    /// </summary>
    public const string OrdersPlace = "reservations.orders.place";

    /// <summary>Back office: read, find and cancel every order.</summary>
    public const string OrdersManage = "reservations.orders.manage";

    /// <summary>Back office: create, deactivate and find discount codes.</summary>
    public const string DiscountsManage = "reservations.discounts.manage";

    /// <summary>Read seat maps, every order and the discount codes.</summary>
    public const string Read = "reservations.read";

    /// <summary>Tenant admins: change the settings of the own tenant.</summary>
    public const string SettingsManageTenant = "reservations.settings.manage-tenant";

    /// <summary>The platform admin: change the default settings of every tenant.</summary>
    public const string SettingsManagePlatform = "reservations.settings.manage-platform";

    /// <summary>Every permission of the module, for <c>AddPermissions</c>: add each new constant here.</summary>
    public static IReadOnlyList<string> All { get; } =
        [
            OrdersPlace,
            OrdersManage,
            DiscountsManage,
            Read,
            SettingsManageTenant,
            SettingsManagePlatform
        ];
}
