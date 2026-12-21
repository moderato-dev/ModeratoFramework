using Catalog.Domain.Shared;
using Microsoft.Extensions.Logging;
using Moderato.Migrations;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Catalog.Database.Migrations.CatalogMigrations),
    CatalogNames.ConnectionStringName)]

namespace Catalog.Database.Migrations;

public static class CatalogMigrations
{
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            CatalogNames.Schema,
            typeof(CatalogMigrations).Assembly,
            loggerFactory);
}
