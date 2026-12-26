namespace Moderato.Modules.Tenants.Infrastructure.Database;

/// <summary>The tenant module's tables in schema <c>tenants</c>; the app's Migrator creates them
/// (<c>Moderato.Modules.Tenants.Migrations</c>).</summary>
public static class TenantsTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "tenants";

    /// <summary>The tenants.</summary>
    public const string TenantsTableName = "Tenants";

    /// <summary>The slugs the tenants hold, current and former.</summary>
    public const string SlugsTableName = "TenantSlugs";

    internal const int SlugMaxLength = 63;
}
