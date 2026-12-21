using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using ModeratoModule.Domain.Shared;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(ModeratoModule.Database.Migrations.ModeratoModuleMigrations),
    ModeratoModuleNames.ConnectionStringName)]

namespace ModeratoModule.Database.Migrations;

public static class ModeratoModuleMigrations
{
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            ModeratoModuleNames.Schema,
            typeof(ModeratoModuleMigrations).Assembly,
            loggerFactory);
}
