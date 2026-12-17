using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moderato.Jobs.Hangfire;
using Moderato.Modules.Audit.Migrations;

namespace Ticketing.Migrator;

/// <summary>
/// What the Migrator runs: every database of the app, each module with its own history (<c>&lt;schema&gt;.VersionInfo</c>).
/// Public so the integration tests run the same code against their test database. The app itself never migrates (ADR-0005).
/// </summary>
public static class DatabaseMigrations
{
    /// <summary>The audit module's database (the host's <c>HostSettings.AuditConnectionStringName</c>).</summary>
    public const string AuditConnectionStringName = "Audit";

    /// <summary>Hangfire's database (the host's <c>HostSettings.JobsConnectionStringName</c>).</summary>
    public const string JobsConnectionStringName = "Jobs";

    /// <summary>The connection string every database falls back to (the host's <c>HostSettings.DefaultConnectionStringName</c>).</summary>
    public const string DefaultConnectionStringName = "Default";

    /// <summary>The host's jobs adapter (<c>HostSettings.JobsAdapter</c>): Hangfire's schema only when it runs the jobs.</summary>
    public const string JobsAdapter = "Host:JobsAdapter";

    /// <summary>Migrates every database: the modules, the audit module, and Hangfire's schema when Hangfire runs the jobs.</summary>
    /// <param name="configuration">Connection strings with the same names as the host's, and <see cref="JobsAdapter"/>.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <param name="isCreatingMissingDatabases">Creates a database that does not exist yet (local development; a deployed database is the infrastructure's).</param>
    /// <param name="loggerFactory">Logs each module and every applied migration (the Migrator's console); none: silent (tests).</param>
    /// <returns>A task that completes when every database is up to date.</returns>
    /// <exception cref="OperationCanceledException">Cancelled: stops between modules (each migration is its own transaction).</exception>
    public static async Task RunAsync(IConfiguration configuration, CancellationToken cancellationToken, bool isCreatingMissingDatabases = false, ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (isCreatingMissingDatabases) await CreateMissingDatabasesAsync(configuration, cancellationToken);
        // Modules: `dotnet new moderato-module` prints the line to add here.
        cancellationToken.ThrowIfCancellationRequested();
        Catalog.Database.Migrations.CatalogMigrations.MigrateUp(ConnectionString(configuration, Catalog.Domain.Shared.CatalogNames.ConnectionStringName), loggerFactory);
        cancellationToken.ThrowIfCancellationRequested();
        Reservations.Database.Migrations.ReservationsMigrations.MigrateUp(ConnectionString(configuration, Reservations.Domain.Shared.ReservationsNames.ConnectionStringName), loggerFactory);
        cancellationToken.ThrowIfCancellationRequested();
        Payments.Database.Migrations.PaymentsMigrations.MigrateUp(ConnectionString(configuration, Payments.Domain.Shared.PaymentsNames.ConnectionStringName), loggerFactory);
        cancellationToken.ThrowIfCancellationRequested();
        AuditMigrations.MigrateUp(ConnectionString(configuration, AuditConnectionStringName), loggerFactory);
        cancellationToken.ThrowIfCancellationRequested();
        if (string.Equals(configuration[JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase))
            await HangfireJobsSchema.InstallAsync(ConnectionString(configuration, JobsConnectionStringName), cancellationToken: cancellationToken);
    }

    /// <summary>The connection string <paramref name="name"/>, else <see cref="DefaultConnectionStringName"/> (as the host reads it).</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="name">The database's connection string name.</param>
    /// <returns>The connection string.</returns>
    public static string ConnectionString(IConfiguration configuration, string name)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetConnectionString(name) ?? configuration.GetConnectionString(DefaultConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{name}' (or '{DefaultConnectionStringName}') is missing.");
    }

    private static async Task CreateMissingDatabasesAsync(IConfiguration configuration, CancellationToken cancellationToken)
    {
        foreach (var connectionString in configuration.GetSection("ConnectionStrings").GetChildren().Select(child => child.Value).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct())
        {
            SqlConnectionStringBuilder builder;
            try { builder = new SqlConnectionStringBuilder(connectionString); }
            catch (ArgumentException) { continue; }   // not a SQL Server connection string (e.g. the Service Bus one)
            var database = builder.InitialCatalog;
            if (string.IsNullOrEmpty(database)) continue;
            builder.InitialCatalog = "master";
            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            // EXEC() takes no function call: build the statement in a variable first. QUOTENAME is NULL above 128 characters.
            command.CommandText = """
                DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@name);
                IF @sql IS NULL THROW 50000, N'The database name is longer than 128 characters.', 1;
                IF DB_ID(@name) IS NULL EXEC(@sql);
                """;
            command.Parameters.AddWithValue("@name", database);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
