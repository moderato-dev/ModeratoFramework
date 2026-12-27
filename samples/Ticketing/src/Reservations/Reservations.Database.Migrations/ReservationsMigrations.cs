using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using Reservations.Domain.Shared;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Reservations.Database.Migrations.ReservationsMigrations),
    ReservationsNames.Module)]

namespace Reservations.Database.Migrations;

public static class ReservationsMigrations
{
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            ReservationsNames.Module,
            FrameworkTables.Outbox | FrameworkTables.Idempotency,
            typeof(ReservationsMigrations).Assembly,
            loggerFactory);
}
