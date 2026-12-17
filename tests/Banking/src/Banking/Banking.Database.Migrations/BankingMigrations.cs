using Banking.Domain.Shared;
using Microsoft.Extensions.Logging;
using Moderato.Migrations;

// The Migrator's generated MigrateReferencedModules(...) finds the module by this marker (ADR-0005).
[assembly: ModuleMigrationsAssembly(typeof(Banking.Database.Migrations.BankingMigrations), BankingNames.ConnectionStringName)]

namespace Banking.Database.Migrations;

/// <summary>
/// Runs the module's migrations, with its own history <c>banking.VersionInfo</c>: from the app's Migrator (the deploy step) and
/// from the integration tests (which run the Migrator's own code), never at app start (ADR-0005).
/// </summary>
public static class BankingMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration (the Migrator's console); none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(connectionString, BankingNames.Schema, typeof(BankingMigrations).Assembly, loggerFactory);
}
