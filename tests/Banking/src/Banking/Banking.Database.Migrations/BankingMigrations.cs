using Banking.Domain.Shared;
using Microsoft.Extensions.Logging;
using Moderato.Migrations;

// The Migrator's generated migrator.AddReferencedModules() finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(
    typeof(Banking.Database.Migrations.BankingMigrations),
    BankingNames.ConnectionStringName)]

namespace Banking.Database.Migrations;

public static class BankingMigrations
{
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            BankingNames.Schema,
            typeof(BankingMigrations).Assembly,
            loggerFactory);
}
