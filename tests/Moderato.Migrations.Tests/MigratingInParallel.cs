using Microsoft.Extensions.Logging;
using Moderato.Migrations.Tests.Fixtures;

namespace Moderato.Migrations.Tests;

/// <summary>
/// Two Migrator runs at once (a retried pipeline step, two container job executions) take turns per module: an
/// application lock <c>Moderato.Migrations:&lt;schema&gt;</c> serialises them, so the second finds the work done
/// instead of failing halfway.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingInParallel(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    [Fact]
    public async Task Two_runs_at_once_both_succeed_and_apply_each_migration_once()
    {
        var connectionString = database.Database.ConnectionString;

        await Task.WhenAll(
            Task.Run(
                () => ModuleMigrations.MigrateUp(
                    connectionString,
                    OrdersMigrations.Schema,
                    FrameworkTables.None,
                    typeof(OrdersMigrations).Assembly),
                TestContext.Current.CancellationToken),
            Task.Run(
                () => ModuleMigrations.MigrateUp(
                    connectionString,
                    OrdersMigrations.Schema,
                    FrameworkTables.None,
                    typeof(OrdersMigrations).Assembly),
                TestContext.Current.CancellationToken));

        Assert.Equal(1, await Sql.ScalarAsync<int>(connectionString, "SELECT COUNT(*) FROM orders.VersionInfo"));
    }
}

/// <summary>
/// The Migrator's console shows what it applied: the run logs through the logger factory it is given.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class LoggingTheMigrations(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    [Fact]
    public void The_module_and_each_applied_migration_are_logged()
    {
        var messages = new MessageCollector();
        using var loggerFactory = LoggerFactory.Create(
            logging => logging.AddProvider(messages).SetMinimumLevel(LogLevel.Information));

        ModuleMigrations.MigrateUp(
            database.Database.ConnectionString,
            OrdersMigrations.Schema,
            FrameworkTables.None,
            typeof(OrdersMigrations).Assembly,
            loggerFactory);

        Assert.Contains(
            messages.Lines,
            line => line.Contains("orders", StringComparison.Ordinal) && line.Contains(
                "up to date",
                StringComparison.Ordinal));
        Assert.Contains(
            messages.Lines,
            line => line.Contains(
                OrdersMigrations.Version.ToString(System.Globalization.CultureInfo.InvariantCulture),
                StringComparison.Ordinal));
    }
}
