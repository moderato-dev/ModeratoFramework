using System.Data;
using System.Reflection;
using FluentMigrator;
using FluentMigrator.Runner;
using FluentMigrator.Runner.Initialization;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Migrations.Framework.Migrations;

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

    /// <summary>Brings the framework <paramref name="tables"/> of the module's schema up to date, then applies the
    /// pending migrations of <paramref name="migrationsAssembly"/>. A migration only some apps need is marked
    /// <c>[Tags("…")]</c>: it stays pending until a run has that tag in <paramref name="tags"/>.</summary>
    public static void MigrateUp(
        string connectionString,
        string schema,
        FrameworkTables tables,
        Assembly migrationsAssembly,
        ILoggerFactory? loggerFactory = null,
        IReadOnlyCollection<string>? tags = null) =>
        MigrateUp(connectionString, schema, tables, migrationsAssembly, migrationsNamespace: null, loggerFactory, tags);

    internal static void MigrateUp(
        string connectionString,
        string schema,
        FrameworkTables tables,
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

        if (tables != FrameworkTables.None)
        {
            Run(
                connectionString,
                new ModuleVersionTable(schema, ModuleVersionTable.FrameworkTableName),
                typeof(M_20261227_0001_CreateOutbox).Assembly,
                typeof(M_20261227_0001_CreateOutbox).Namespace,
                loggerFactory,
                TagsOf(tables));
        }

        // A new module can have framework tables only: FluentMigrator refuses an assembly without migrations.
        if (tables == FrameworkTables.None || HasMigrations(migrationsAssembly))
        {
            Run(
                connectionString,
                new ModuleVersionTable(schema),
                migrationsAssembly,
                migrationsNamespace,
                loggerFactory,
                tags ?? []);
        }

        LogUpToDate(logger, schema);
        // Closing the lock connection releases the session lock.
    }

    private static string[] TagsOf(FrameworkTables tables) =>
    [
        .. Enum.GetValues<FrameworkTables>()
            .Where(table => table != FrameworkTables.None && tables.HasFlag(table))
            .Select(table => table.ToString()),
    ];

    private static bool HasMigrations(Assembly assembly) =>
        assembly.GetExportedTypes().Any(type => type.IsDefined(typeof(MigrationAttribute), inherit: false));

    private static void Run(
        string connectionString,
        ModuleVersionTable history,
        Assembly migrationsAssembly,
        string? migrationsNamespace,
        ILoggerFactory loggerFactory,
        IReadOnlyCollection<string> tags)
    {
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
            .Configure<RunnerOptions>(options => options.Tags = [.. tags])
            .AddScoped<IVersionTableMetaData>(_ => history)
            .BuildServiceProvider(validateScopes: false);
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp();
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
