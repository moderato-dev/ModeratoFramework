namespace Catalog.Application.Contracts;

/// <summary>
/// The module's permissions: each is an authorization policy of the same name (<c>AddPermissions</c>) and a
/// <c>permission</c>
/// claim value, <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c>. Flat constants: nested public types trip CA1034.
/// </summary>
public static class CatalogPermissions
{
    /// <summary>Create halls and change their layout.</summary>
    public const string HallsManage = "catalog.halls.manage";

    /// <summary>Schedule performances, set their prices, change, put on sale and cancel them.</summary>
    public const string PerformancesManage = "catalog.performances.manage";

    /// <summary>Open venues (on the organisation).</summary>
    public const string VenuesCreate = "catalog.venues.create";

    /// <summary>Change the name and the slug of a venue (on the venue).</summary>
    public const string VenuesManage = "catalog.venues.manage";

    /// <summary>Read halls and performances.</summary>
    public const string Read = "catalog.read";

    /// <summary>Every permission of the module, for <c>AddPermissions</c>: add each new constant here.</summary>
    public static IReadOnlyList<string> All { get; } =
        [
            HallsManage,
            PerformancesManage,
            VenuesCreate,
            VenuesManage,
            Read
        ];
}
