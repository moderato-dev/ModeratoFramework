using Catalog.Domain.Shared;
using Microsoft.Extensions.Logging;
using Moderato.Migrations;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Catalog.Database.Migrations.CatalogMigrations),
    CatalogNames.ConnectionStringName)]

namespace Catalog.Database.Migrations;

/// <summary>
/// Runs the module's migrations, with its own history <c>catalog.VersionInfo</c>: from the app's Migrator (the deploy
/// step) and from the integration tests (which run the Migrator's own code), never at app start (ADR-0005).
/// </summary>
public static class CatalogMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none:
    /// silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            CatalogNames.Schema,
            typeof(CatalogMigrations).Assembly,
            loggerFactory);
}
