using Banking.Domain.Shared;
using Moderato.Migrations;

namespace Banking.Database.Migrations;

/// <summary>
/// Runs the module's migrations, with its own history <c>banking.VersionInfo</c>: from the app's Migrator (the deploy step) and
/// from the integration tests (which run the Migrator's own code), never at app start (ADR-0005).
/// </summary>
public static class BankingMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    public static void MigrateUp(string connectionString) =>
        ModuleMigrations.MigrateUp(connectionString, BankingNames.Schema, typeof(BankingMigrations).Assembly);
}
