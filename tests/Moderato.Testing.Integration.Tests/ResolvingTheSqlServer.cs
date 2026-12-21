using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

/// <summary>
/// ADR-0017: MODERATO_TEST_SQL, then Testcontainers when a Docker daemon answers, else fail. Never skip.
/// </summary>
public sealed class ResolvingTheSqlServer
{
    private const string HarnessConnectionString = "Server=sql.harness,1433;User "
        + "ID=sa;Password=Harness1!;TrustServerCertificate=True";

    private static Func<string, string?> Environment(string? testSql) =>
        name => name == TestSqlServer.ConnectionStringVariable ? testSql : null;

    private static Task NoWait(TimeSpan wait, CancellationToken cancellationToken) => Task.CompletedTask;

    [Fact]
    public async Task MODERATO_TEST_SQL_wins_and_Docker_is_not_even_probed()
    {
        var containers = new FakeContainers(isDockerAvailable: true);
        await using var server = new TestSqlServer(Environment(HarnessConnectionString), containers);

        await server.InitializeAsync();

        Assert.Equal(SqlServerSource.EnvironmentVariable, server.Source);
        Assert.Contains("sql.harness", server.ConnectionString, StringComparison.Ordinal);
        Assert.Equal(0, containers.ProbeCount);
        Assert.Null(containers.Started);
    }

    [Fact]
    public async Task Without_MODERATO_TEST_SQL_a_container_is_started_when_a_Docker_daemon_answers()
    {
        var containers = new FakeContainers(isDockerAvailable: true);
        await using var server = new TestSqlServer(Environment(null), containers);

        await server.InitializeAsync();

        Assert.Equal(SqlServerSource.Testcontainers, server.Source);
        Assert.Equal(FakeContainers.ContainerConnectionString, server.ConnectionString);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_MODERATO_TEST_SQL_counts_as_not_set(string blank)
    {
        var containers = new FakeContainers(isDockerAvailable: true);
        await using var server = new TestSqlServer(Environment(blank), containers);

        await server.InitializeAsync();

        Assert.Equal(SqlServerSource.Testcontainers, server.Source);
    }

    [Fact]
    public async Task The_container_is_removed_when_the_test_run_ends()
    {
        var containers = new FakeContainers(isDockerAvailable: true);
        var server = new TestSqlServer(Environment(null), containers);
        await server.InitializeAsync();

        await server.DisposeAsync();

        Assert.True(containers.Started!.IsDisposed);
    }

    [Fact]
    public async Task A_container_that_exits_at_start_is_started_again()
    {
        var containers = new FakeContainers(
            isDockerAvailable: true,
            failedStarts: TestSqlServer.ContainerStartAttempts - 1);
        await using var server = new TestSqlServer(Environment(null), containers, NoWait);

        await server.InitializeAsync();

        Assert.Equal(SqlServerSource.Testcontainers, server.Source);
        Assert.Equal(TestSqlServer.ContainerStartAttempts, containers.StartAttempts);
    }

    [Fact]
    public async Task Each_new_start_waits_a_little_longer_than_the_one_before()
    {
        var waits = new List<TimeSpan>();
        var containers = new FakeContainers(
            isDockerAvailable: true,
            failedStarts: TestSqlServer.ContainerStartAttempts - 1);
        await using var server = new TestSqlServer(Environment(null), containers, (wait, _) =>
        {
            waits.Add(wait);
            return Task.CompletedTask;
        });

        await server.InitializeAsync();

        Assert.Equal([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)], waits);
    }

    [Fact]
    public async Task A_container_that_never_starts_fails_with_the_last_error_and_the_way_out()
    {
        var containers = new FakeContainers(isDockerAvailable: true, failedStarts: int.MaxValue);
        await using var server = new TestSqlServer(Environment(null), containers, NoWait);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await server.InitializeAsync());

        Assert.Equal(TestSqlServer.ContainerStartAttempts, containers.StartAttempts);
        Assert.Contains($"attempt {TestSqlServer.ContainerStartAttempts}", error.Message, StringComparison.Ordinal);
        Assert.Contains("MODERATO_TEST_SQL", error.Message, StringComparison.Ordinal);
        Assert.Contains("memory", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_MODERATO_TEST_SQL_and_without_Docker_it_fails_with_instructions_instead_of_skipping()
    {
        await using var server = new TestSqlServer(Environment(null), new FakeContainers(isDockerAvailable: false));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await server.InitializeAsync());

        Assert.Contains("MODERATO_TEST_SQL", error.Message, StringComparison.Ordinal);
        Assert.Contains("eval \"$(bash scripts/dev/start-sql.sh)\"", error.Message, StringComparison.Ordinal);
        Assert.Contains("Docker", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_malformed_MODERATO_TEST_SQL_fails_naming_the_variable()
    {
        await using var server = new TestSqlServer(
            Environment("not a connection string"),
            new FakeContainers(isDockerAvailable: true));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await server.InitializeAsync());

        Assert.Contains("MODERATO_TEST_SQL", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_connection_string_is_unavailable_before_initialization()
    {
        await using var server = new TestSqlServer(
            Environment(HarnessConnectionString),
            new FakeContainers(isDockerAvailable: false));

        Assert.Throws<InvalidOperationException>(() => server.ConnectionString);
    }
}
