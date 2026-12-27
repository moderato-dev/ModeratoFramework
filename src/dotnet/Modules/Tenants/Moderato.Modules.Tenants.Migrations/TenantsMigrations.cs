using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Tenants.Migrations;

/// <summary>Runs the tenant module's migrations, with its own history <c>tenants.VersionInfo</c>.</summary>
public static class TenantsMigrations
{
    /// <summary>The module's schema (<c>TenantsModule.ModuleName</c>).</summary>
    public const string Schema = "tenants";

    /// <summary>Applies the tenant module's pending migrations.</summary>
    /// <param name="connectionString">The tenant database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(TenantsMigrations).Assembly,
            loggerFactory);
}
