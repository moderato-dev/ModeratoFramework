using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class TheSharedSqlServer(
    TestSqlServer server
)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Comes_from_MODERATO_TEST_SQL_when_set_and_from_Testcontainers_otherwise()
    {
        var expected = string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable(TestSqlServer.ConnectionStringVariable))
            ? SqlServerSource.Testcontainers
            : SqlServerSource.EnvironmentVariable;
        TestContext.Current.TestOutputHelper?.WriteLine($"SQL Server source: {server.Source}");

        Assert.Equal(expected, server.Source);
    }

    [Fact]
    public async Task A_test_database_is_dropped_when_disposed()
    {
        var database = await server.CreateDatabaseAsync(nameof(TheSharedSqlServer), cancellationToken: Cancellation);
        Assert.True(await Sql.DatabaseExistsAsync(server, database.Name));

        await database.DisposeAsync();

        Assert.False(await Sql.DatabaseExistsAsync(server, database.Name));
    }

    [Fact]
    public async Task A_test_database_with_open_connections_is_dropped_too()
    {
        var database = await server.CreateDatabaseAsync(nameof(TheSharedSqlServer), cancellationToken: Cancellation);
        await using var open = new Microsoft.Data.SqlClient.SqlConnection(database.ConnectionString);
        await open.OpenAsync(Cancellation);

        await database.DisposeAsync();

        Assert.False(await Sql.DatabaseExistsAsync(server, database.Name));
    }

    [Fact]
    public async Task A_failing_migration_surfaces_and_leaves_no_database()
    {
        const string testClass = "FailingMigration";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => server.CreateDatabaseAsync(
            testClass, (_, _) => throw new InvalidOperationException("Migration 42 failed"), Cancellation));

        Assert.Equal("Migration 42 failed", error.Message);
        Assert.Equal(0, await Sql.CountDatabasesAsync(server, $"{TestDatabase.NamePrefix}{testClass}_"));
    }

    [Fact]
    public async Task Stale_test_databases_from_crashed_runs_are_dropped_by_prefix_and_age()
    {
        var prefix = $"{TestDatabase.NamePrefix}stale_{Guid.NewGuid():N}_";
        await TestDatabase.CreateAsync(server.ConnectionString, prefix + "crashed", migrate: null, Cancellation);

        await TestDatabase.DropStaleAsync(server.ConnectionString, prefix, olderThan: TimeSpan.Zero, Cancellation);

        Assert.Equal(0, await Sql.CountDatabasesAsync(server, prefix));
    }

    [Fact]
    public async Task Young_test_databases_survive_the_stale_cleanup()
    {
        var prefix = $"{TestDatabase.NamePrefix}young_{Guid.NewGuid():N}_";
        await using var running = await TestDatabase.CreateAsync(
            server.ConnectionString,
            prefix + "running",
            migrate: null,
            Cancellation);

        await TestDatabase.DropStaleAsync(
            server.ConnectionString,
            prefix,
            olderThan: TimeSpan.FromHours(1),
            Cancellation);

        Assert.True(await Sql.DatabaseExistsAsync(server, running.Name));
    }
}
