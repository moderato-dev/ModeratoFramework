using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Moderato.Migrations;

public sealed class MigratorBuilder
{
    private readonly List<MigratorStep> steps = [];

    public MigratorBuilder()
        : this(new ConfigurationBuilder().Build())
    {
    }

    public MigratorBuilder(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        Configuration = configuration;
    }

    /// <summary>The Migrator's configuration, for a step that needs more than its connection string.</summary>
    public IConfiguration Configuration { get; }

    public IReadOnlyList<MigratorStep> Steps => steps;

    public MigratorBuilder Add(
        string connectionStringName,
        Func<string, ILoggerFactory?, CancellationToken, Task> migrate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionStringName);
        ArgumentNullException.ThrowIfNull(migrate);
        steps.Add(new MigratorStep(connectionStringName, migrate));
        return this;
    }

    public MigratorBuilder Add(string connectionStringName, Action<string, ILoggerFactory?> migrate)
    {
        ArgumentNullException.ThrowIfNull(migrate);
        return Add(connectionStringName, (connectionString, loggerFactory, _) =>
        {
            migrate(connectionString, loggerFactory);
            return Task.CompletedTask;
        });
    }

    public MigratorBuilder AddBffSessions(string connectionStringName = ModeratoMigrator.DefaultConnectionStringName) =>
        Add(connectionStringName, BffSessionStoreMigrations.MigrateUp);
}

public sealed class MigratorStep(
    string connectionStringName,
    Func<string, ILoggerFactory?, CancellationToken, Task> migrate
)
{
    public string ConnectionStringName { get; } = connectionStringName;

    public Func<string, ILoggerFactory?, CancellationToken, Task> Migrate { get; } = migrate;
}
