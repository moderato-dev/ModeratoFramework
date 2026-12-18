using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moderato.Jobs.Hangfire;
using Moderato.Migrations;
using Moderato.Modules.Audit.Migrations;

namespace Banking.Migrator;

/// <summary>
/// What the Migrator runs: every database of the app, each module with its own history. Public so the integration tests run
/// the same code against their test database. The app itself never migrates (ADR-0005).
/// </summary>
public static class DatabaseMigrations
{
    /// <summary>The audit module's database (the host's <c>HostSettings.AuditConnectionStringName</c>).</summary>
    public const string AuditConnectionStringName = "Audit";

    /// <summary>Hangfire's database (the host's <c>HostSettings.JobsConnectionStringName</c>).</summary>
    public const string JobsConnectionStringName = "Jobs";

    /// <summary>The host's jobs adapter (<c>HostSettings.JobsAdapter</c>): Hangfire's schema only when it runs the jobs.</summary>
    public const string JobsAdapter = "Host:JobsAdapter";

    /// <summary>Migrates the modules, the audit module, and Hangfire's schema when Hangfire runs the jobs.</summary>
    /// <param name="configuration">Connection strings with the same names as the host's, and <see cref="JobsAdapter"/>.</param>
    /// <param name="cancellationToken">Cancels the run between modules (each migration is its own transaction).</param>
    /// <param name="loggerFactory">Logs each module and every applied migration (the Migrator's console); none: silent (tests).</param>
    /// <returns>A task that completes when every database is up to date.</returns>
    public static async Task RunAsync(IConfiguration configuration, CancellationToken cancellationToken, ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        // Modules: every referenced <M>.Database.Migrations ([assembly: ModuleMigrationsAssembly]), generated, in name order.
        ReferencedModuleMigrations.MigrateReferencedModules(name => Required(configuration, name), loggerFactory, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        AuditMigrations.MigrateUp(Required(configuration, AuditConnectionStringName), loggerFactory);
        cancellationToken.ThrowIfCancellationRequested();
        if (string.Equals(configuration[JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase))
            await HangfireJobsSchema.InstallAsync(Required(configuration, JobsConnectionStringName), cancellationToken: cancellationToken);
    }

    private static string Required(IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name) ?? throw new InvalidOperationException($"Connection string '{name}' is missing.");
}
