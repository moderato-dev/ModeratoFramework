using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using Payments.Domain.Shared;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Payments.Database.Migrations.PaymentsMigrations),
    PaymentsNames.ConnectionStringName)]

namespace Payments.Database.Migrations;

public static class PaymentsMigrations
{
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            PaymentsNames.Schema,
            typeof(PaymentsMigrations).Assembly,
            loggerFactory);
}
