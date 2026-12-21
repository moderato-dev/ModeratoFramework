using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using ModeratoModule.Domain.Shared;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(ModeratoModule.Database.Migrations.ModeratoModuleMigrations),
    ModeratoModuleNames.ConnectionStringName)]

namespace ModeratoModule.Database.Migrations;

/// <summary>
/// Runs the module's migrations, with its own history <c>moderatoModule.VersionInfo</c>: from the app's Migrator (the
/// deploy step) and from the module integration tests (which migrate the module alone with `MigrateUp`; the Migrator
/// runs in the app's FlowTests), never at app start (ADR-0005).
/// </summary>
public static class ModeratoModuleMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none:
    /// silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            ModeratoModuleNames.Schema,
            typeof(ModeratoModuleMigrations).Assembly,
            loggerFactory);
}
