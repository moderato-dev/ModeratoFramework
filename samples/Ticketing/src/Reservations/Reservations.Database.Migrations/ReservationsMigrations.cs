using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using Reservations.Domain.Shared;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Reservations.Database.Migrations.ReservationsMigrations),
    ReservationsNames.ConnectionStringName)]

namespace Reservations.Database.Migrations;

/// <summary>
/// Runs the module's migrations, with its own history <c>reservations.VersionInfo</c>: from the app's Migrator (the
/// deploy step) and from the integration tests (which run the Migrator's own code), never at app start (ADR-0005).
/// </summary>
public static class ReservationsMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none:
    /// silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            ReservationsNames.Schema,
            typeof(ReservationsMigrations).Assembly,
            loggerFactory);
}
