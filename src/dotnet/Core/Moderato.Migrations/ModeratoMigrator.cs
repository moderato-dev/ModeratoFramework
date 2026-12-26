using System.Runtime.InteropServices;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moderato.Migrations;

/// <summary>
/// The app's Migrator, the deploy step before the new version starts (ADR-0005). Exit code 0: every database is up to
/// date; 1: a migration failed, a connection string is missing, or the run was stopped (Ctrl+C, SIGTERM: between
/// steps).
/// </summary>
public static partial class ModeratoMigrator
{
    public const string ConnectionStringsSection = "ConnectionStrings";

    public const string DefaultConnectionStringName = "Default";

    public static async Task<int> RunAsync(string[] args, Action<MigratorBuilder> configure)
    {
        var builder = Host.CreateApplicationBuilder(args);
        using var host = builder.Build();
        var loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger(typeof(ModeratoMigrator));
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancelKeyPress = (_, keyPress) =>
        {
            keyPress.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancelKeyPress;
        using var termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, signal =>
        {
            signal.Cancel = true;
            cancellation.Cancel();
        });

        try
        {
            await MigrateAsync(
                builder.Configuration,
                configure,
                cancellation.Token,
                builder.Environment.IsDevelopment(),
                loggerFactory);
            LogUpToDate(logger);
            return 0;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            LogStopped(logger);
            return 1;
        }
#pragma warning disable CA1031 // The process boundary: any failure is logged and becomes exit code 1 for the runner.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailed(logger, exception);
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelKeyPress;
        }
    }

    public static async Task MigrateAsync(
        IConfiguration configuration,
        Action<MigratorBuilder> configure,
        CancellationToken cancellationToken,
        bool isCreatingMissingDatabases = false,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configure);
        var migrator = new MigratorBuilder(configuration);
        configure(migrator);

        using var tenants = ConfiguredTenantIds.Use(configuration);
        if (isCreatingMissingDatabases)
            await CreateMissingDatabasesAsync(configuration, cancellationToken);

        foreach (var step in migrator.Steps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await step.Migrate(
                ConnectionString(configuration, step.ConnectionStringName),
                loggerFactory,
                cancellationToken);
        }
    }

    public static string ConnectionString(IConfiguration configuration, string name)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetConnectionString(name) ?? configuration.GetConnectionString(DefaultConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{name}' (or '{DefaultConnectionStringName}') is missing.");
    }

    // Local development only: a deployed database belongs to the infrastructure.
    private static async Task CreateMissingDatabasesAsync(
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var connectionStrings = configuration.GetSection(ConnectionStringsSection).GetChildren()
            .Select(child => child.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal);
        foreach (var connectionString in connectionStrings)
        {
            SqlConnectionStringBuilder builder;
            try
            {
                builder = new SqlConnectionStringBuilder(connectionString);
            }
            catch (ArgumentException)
            {
                continue;   // not a SQL Server connection string (e.g. the Service Bus one)
            }

            var database = builder.InitialCatalog;
            if (string.IsNullOrEmpty(database))
                continue;

            builder.InitialCatalog = "master";
            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            // EXEC() takes no function call: build the statement in a variable first. QUOTENAME is NULL above 128
            // characters.
            command.CommandText = """
                DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@name);
                IF @sql IS NULL THROW 50000, N'The database name is longer than 128 characters.', 1;
                IF DB_ID(@name) IS NULL EXEC(@sql);
                """;
            command.Parameters.AddWithValue("@name", database);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Every database is up to date")]
    private static partial void LogUpToDate(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Stopped before every database was migrated; run the Migrator again")]
    private static partial void LogStopped(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "A migration failed; the databases are at the last applied migration")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
