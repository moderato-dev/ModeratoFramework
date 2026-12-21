using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using Payments.Domain.Shared;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Payments.Database.Migrations.PaymentsMigrations),
    PaymentsNames.ConnectionStringName)]

namespace Payments.Database.Migrations;

/// <summary>
/// Runs the module's migrations, with its own history <c>payments.VersionInfo</c>: from the app's Migrator (the deploy
/// step) and from the integration tests (which run the Migrator's own code), never at app start (ADR-0005).
/// </summary>
public static class PaymentsMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none:
    /// silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            PaymentsNames.Schema,
            typeof(PaymentsMigrations).Assembly,
            loggerFactory);
}
