using Microsoft.Extensions.Configuration;

namespace Moderato.Migrations.Tests;

public sealed class RunningTheMigrator
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_step_runs_in_order_with_its_own_connection_string()
    {
        var configuration = Configuration(("Default", "Server=default"), ("Audit", "Server=audit"));
        var ran = new List<string>();

        await ModeratoMigrator.MigrateAsync(configuration, migrator => migrator
            .Add("Catalog", (connectionString, _) => ran.Add($"Catalog:{connectionString}"))
            .Add("Audit", (connectionString, _, _) =>
            {
                ran.Add($"Audit:{connectionString}");
                return Task.CompletedTask;
            }), Cancellation);

        Assert.Equal(["Catalog:Server=default", "Audit:Server=audit"], ran);
    }

    [Fact]
    public void A_database_without_its_own_connection_string_uses_Default()
    {
        var configuration = Configuration(("Default", "Server=default"));

        Assert.Equal("Server=default", ModeratoMigrator.ConnectionString(configuration, "Catalog"));
    }

    [Fact]
    public void A_missing_connection_string_names_both_the_database_and_Default()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => ModeratoMigrator.ConnectionString(Configuration(), "Catalog"));

        Assert.Contains("'Catalog'", error.Message, StringComparison.Ordinal);
        Assert.Contains("'Default'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cancelled_run_stops_before_the_next_step()
    {
        using var cancellation = new CancellationTokenSource();
        var ran = new List<string>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ModeratoMigrator.MigrateAsync(
            Configuration(("Default", "Server=default")),
            migrator => migrator
                .Add("First", (_, _) =>
                {
                    ran.Add("First");
                    cancellation.Cancel();
                })
                .Add("Second", (_, _) => ran.Add("Second")),
            cancellation.Token));

        Assert.Equal(["First"], ran);
    }

    [Fact]
    public async Task The_process_exits_with_0_when_every_database_is_up_to_date()
    {
        var connectionStrings = new List<string>();

        var exitCode = await ModeratoMigrator.RunAsync(
            ["--ConnectionStrings:Default=Server=from-args"],
            migrator => migrator.Add("Catalog", (connectionString, _) => connectionStrings.Add(connectionString)));

        Assert.Equal(0, exitCode);
        Assert.Equal(["Server=from-args"], connectionStrings);
    }

    [Fact]
    public async Task The_process_exits_with_1_when_a_migration_fails()
    {
        var exitCode = await ModeratoMigrator.RunAsync(
            ["--ConnectionStrings:Default=Server=from-args"],
            migrator => migrator.Add("Catalog", (_, _) => throw new InvalidOperationException("Broken migration")));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task The_process_exits_with_1_when_a_connection_string_is_missing()
    {
        var exitCode = await ModeratoMigrator.RunAsync([], migrator => migrator.Add("Catalog", (_, _) => { }));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public void The_BFF_session_table_migrates_in_the_Default_database()
    {
        var builder = new MigratorBuilder().AddBffSessions();

        Assert.Equal(["Default"], builder.Steps.Select(step => step.ConnectionStringName));
    }

    private static IConfiguration Configuration(params (string Name, string Value)[] connectionStrings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(connectionStrings.Select(entry =>
                new KeyValuePair<string, string?>(
                    $"{ModeratoMigrator.ConnectionStringsSection}:{entry.Name}",
                    entry.Value)))
            .Build();
}
