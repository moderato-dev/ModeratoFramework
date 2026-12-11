using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Data.SqlClient;
using Moderato.Jobs.Hangfire;

namespace ModeratoApp.Host.Migrations;

/// <summary>
/// <c>dotnet ModeratoApp.Host.dll migrate</c>: the deploy pipeline's step before the new version starts, with an identity that may
/// run DDL. The app itself never migrates at start (ADR-0005). Each module keeps its own version table.
/// </summary>
public static class DatabaseMigrations
{
    /// <summary>The command-line verb.</summary>
    public const string Command = "migrate";

    /// <summary>Migrates every database of the host: the modules, the audit module, and Hangfire's schema when Hangfire runs the jobs.</summary>
    /// <param name="configuration">The host's configuration (connection strings, <see cref="HostSettings.JobsAdapter"/>).</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <param name="isCreatingMissingDatabases">Creates a database that does not exist yet (local development; a deployed database is the infrastructure's).</param>
    /// <returns>A task that completes when every database is up to date.</returns>
    public static async Task RunAsync(IConfiguration configuration, CancellationToken cancellationToken, bool isCreatingMissingDatabases = false)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (isCreatingMissingDatabases) await CreateMissingDatabasesAsync(configuration, cancellationToken);
        // Modules: `dotnet new moderato-module` prints the line to add here, e.g.
        //   CatalogMigrations.MigrateUp(HostSettings.ConnectionString(configuration, CatalogNames.ConnectionStringName));
        MigrateAudit(HostSettings.ConnectionString(configuration, HostSettings.AuditConnectionStringName));
        if (string.Equals(configuration[HostSettings.JobsAdapter], "Hangfire", StringComparison.OrdinalIgnoreCase))
            await HangfireJobsSchema.InstallAsync(HostSettings.ConnectionString(configuration, HostSettings.JobsConnectionStringName), cancellationToken: cancellationToken);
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
            command.CommandText = "IF DB_ID(@name) IS NULL EXEC('CREATE DATABASE ' + QUOTENAME(@name));";
            command.Parameters.AddWithValue("@name", database);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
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
