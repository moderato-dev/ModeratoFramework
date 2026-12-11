using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Moderato.Jobs.Hangfire;

namespace Ticketing.Host.Migrations;

/// <summary>
/// <c>dotnet Ticketing.Host.dll migrate</c>: the deploy pipeline's step before the new version starts, with an identity that may
/// run DDL. The app itself never migrates at start (ADR-0005). Each module keeps its own version table.
/// </summary>
public static class DatabaseMigrations
{
    /// <summary>The command-line verb.</summary>
    public const string Command = "migrate";

    /// <summary>Migrates every database of the host: the modules, the audit module, and Hangfire's schema when Hangfire runs the jobs.</summary>
    /// <param name="configuration">The host's configuration (connection strings, <see cref="HostSettings.JobsAdapter"/>).</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when every database is up to date.</returns>
    public static async Task RunAsync(IConfiguration configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        // Modules: `dotnet new moderato-module` prints the line to add here.
        Catalog.Infrastructure.Database.Migrations.CatalogMigrations.MigrateUp(HostSettings.ConnectionString(configuration, Catalog.Domain.Shared.CatalogNames.ConnectionStringName));
        Reservations.Infrastructure.Database.Migrations.ReservationsMigrations.MigrateUp(HostSettings.ConnectionString(configuration, Reservations.Domain.Shared.ReservationsNames.ConnectionStringName));
        Payments.Infrastructure.Database.Migrations.PaymentsMigrations.MigrateUp(HostSettings.ConnectionString(configuration, Payments.Domain.Shared.PaymentsNames.ConnectionStringName));
        MigrateAudit(HostSettings.ConnectionString(configuration, HostSettings.AuditConnectionStringName));
        if (string.Equals(configuration[HostSettings.JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase))
            await HangfireJobsSchema.InstallAsync(HostSettings.ConnectionString(configuration, HostSettings.JobsConnectionStringName), cancellationToken: cancellationToken);
    }

    /// <summary>Migrates the audit module's database. Public so a module's integration tests can prepare it next to their own.</summary>
    /// <param name="connectionString">The audit database, with rights to run DDL.</param>
    public static void MigrateAudit(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        using var services = new ServiceCollection()
            .AddFluentMigratorCore()
            .ConfigureRunner(runner => runner
                .AddSqlServer()
                .WithGlobalConnectionString(connectionString)
                .ScanIn(typeof(CreateAuditTables).Assembly).For.Migrations())
            .AddScoped<IVersionTableMetaData>(_ => new AuditVersionTable())
            .BuildServiceProvider(validateScopes: false);
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp();
    }
}
