using System.Data;
using System.Reflection;
using FluentMigrator.Runner;
using FluentMigrator.Runner.Initialization;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Moderato.Migrations;

/// <summary>Runs one module's FluentMigrator migrations (ADR-0005): from the app's Migrator and from the integration
/// tests (which run the Migrator's own code), never at app start. A container of its own per module, so each keeps its
/// own history (<see cref="ModuleVersionTable"/>). Runs of the same module take turns: an exclusive application lock
/// <c>Moderato.Migrations:&lt;schema&gt;</c> (<c>sp_getapplock</c>, session owned, on a connection of its own) is held
/// for the whole run, so a second Migrator started at the same time waits and then finds nothing to do.</summary>
public static partial class ModuleMigrations
{
    /// <summary>How long a run waits for another run of the same module before it fails.</summary>
    public static readonly TimeSpan LockTimeout = TimeSpan.FromMinutes(10);

    // SqlClient's 30 seconds stop a migration that rebuilds a table of millions of rows.
    private static readonly TimeSpan StatementTimeout = TimeSpan.FromHours(1);

    /// <summary>Applies the pending migrations of <paramref name="migrationsAssembly"/> to the module's schema. An
    /// optional migration, for columns only some apps need, is marked <c>[Tags("…")]</c> and runs only with that tag in
    /// <paramref name="tags"/>; without it, it stays pending and a later run with the tag still applies it.</summary>
    public static void MigrateUp(
        string connectionString,
        string schema,
        Assembly migrationsAssembly,
        ILoggerFactory? loggerFactory = null,
        IReadOnlyCollection<string>? tags = null) =>
        MigrateUp(connectionString, schema, migrationsAssembly, migrationsNamespace: null, loggerFactory, tags);

    internal static void MigrateUp(
        string connectionString,
        string schema,
        Assembly migrationsAssembly,
        string? migrationsNamespace,
        ILoggerFactory? loggerFactory,
        IReadOnlyCollection<string>? tags)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        ArgumentNullException.ThrowIfNull(migrationsAssembly);
        loggerFactory ??= NullLoggerFactory.Instance;
        var logger = loggerFactory.CreateLogger(typeof(ModuleMigrations));

        // Not pooled: a connection returned to the pool keeps its session lock until it is used again.
        using var lockConnection = new SqlConnection(
            new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        lockConnection.Open();
        Acquire(lockConnection, schema);
        LogMigrating(logger, schema);

        using var services = new ServiceCollection()
            .AddSingleton(loggerFactory)
            .AddFluentMigratorCore()
            .ConfigureRunner(runner => runner
                .AddSqlServer()
                .WithGlobalConnectionString(connectionString)
                .WithGlobalCommandTimeout(StatementTimeout)
                .ScanIn(migrationsAssembly).For.Migrations())
            .Configure<TypeFilterOptions>(options =>
            {
                options.Namespace = migrationsNamespace;
                options.NestedNamespaces = migrationsNamespace is not null;
            })
            .Configure<RunnerOptions>(options => options.Tags = [.. tags ?? []])
            .AddScoped<IVersionTableMetaData>(_ => new ModuleVersionTable(schema))
            .BuildServiceProvider(validateScopes: false);
        using (var scope = services.CreateScope())
            scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp();

        LogUpToDate(logger, schema);
        // Closing the lock connection releases the session lock.
    }

    private static void Acquire(SqlConnection connection, string schema)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "sp_getapplock";
        command.CommandType = CommandType.StoredProcedure;
        command.CommandTimeout = (int)LockTimeout.TotalSeconds + 30;
        command.Parameters.AddWithValue("@Resource", $"Moderato.Migrations:{schema}");
        command.Parameters.AddWithValue("@LockMode", "Exclusive");
        command.Parameters.AddWithValue("@LockOwner", "Session");
        command.Parameters.AddWithValue("@LockTimeout", (int)LockTimeout.TotalMilliseconds);
        var result = command.Parameters.Add("@Result", SqlDbType.Int);
        result.Direction = ParameterDirection.ReturnValue;
        command.ExecuteNonQuery();
        if ((int)result.Value < 0)
            throw new TimeoutException(
                $"Another run held the migration lock of schema '{schema}' for more than {LockTimeout} (sp_getapplock "
                + $"returned {result.Value}).");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrating schema {Schema}")]
    private static partial void LogMigrating(ILogger logger, string schema);

    [LoggerMessage(Level = LogLevel.Information, Message = "Schema {Schema} is up to date")]
    private static partial void LogUpToDate(ILogger logger, string schema);
}
