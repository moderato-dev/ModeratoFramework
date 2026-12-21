using Microsoft.Data.SqlClient;
using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// The SQL Server of a test run, shared by every test class of the assembly (ADR-0017). Register it once:
/// <c>[assembly: AssemblyFixture(typeof(TestSqlServer))]</c>. Resolution order: <c>MODERATO_TEST_SQL</c>, else a
/// Testcontainers SQL Server when a Docker daemon answers (one per run, memory-capped, started again when it exits at
/// start, removed at the end), else a failure that says how to get one. Never skips.
/// </summary>
public sealed class TestSqlServer : IAsyncLifetime
{
    /// <summary>The environment variable with a server-level connection string; wins over Docker.</summary>
    public const string ConnectionStringVariable = "MODERATO_TEST_SQL";

    internal const string NoSqlServerMessage =
        "No SQL Server for integration tests "
        + "(ADR-0017): " + ConnectionStringVariable + " is not set and no Docker daemon answered. "
        + "In the devcontainer run: eval \"$(bash scripts/dev/start-sql.sh)\" (starts the in-image SQL Server and "
            + "exports "
        + ConnectionStringVariable + "). Elsewhere set " + ConnectionStringVariable
        + " to a server-level connection string (sidecar, host, compose 'sql' service), or start Docker so "
            + "Testcontainers can run one.";

    /// <summary>
    /// How often a container that exits at start (memory pressure on a busy host) is started before the run fails; 5 s
    /// × attempt between starts.
    /// </summary>
    internal const int ContainerStartAttempts = 3;

    private readonly Func<string, string?> _environment;
    private readonly ISqlServerContainers _containers;
    private readonly Func<TimeSpan, CancellationToken, Task> _wait;
    private readonly Lock _cleanupLock = new();
    private IRunningSqlServer? _container;
    private string? _connectionString;
    private Task? _staleCleanup;

    /// <summary>Creates the fixture; xUnit calls <see cref="InitializeAsync"/> before the first test.</summary>
    public TestSqlServer()
        : this(Environment.GetEnvironmentVariable, new TestcontainersSqlServer())
    {
    }

    internal TestSqlServer(Func<string, string?> environment, ISqlServerContainers containers)
        : this(environment, containers, Task.Delay)
    {
    }

    internal TestSqlServer(
        Func<string, string?> environment,
        ISqlServerContainers containers,
        Func<TimeSpan, CancellationToken, Task> wait)
    {
        _environment = environment;
        _containers = containers;
        _wait = wait;
    }

    /// <summary>Where the server came from; <see cref="SqlServerSource.None"/> before initialization.</summary>
    public SqlServerSource Source { get; private set; }

    /// <summary>
    /// The server-level connection string. Databases get their own: <see cref="CreateDatabaseAsync"/>.
    /// </summary>
    public string ConnectionString => _connectionString ?? throw new InvalidOperationException(
        $"{nameof(TestSqlServer)} is not initialized. Register it as a fixture so xUnit initializes it: [assembly: "
        + $"AssemblyFixture(typeof({nameof(TestSqlServer)}))].");

    /// <summary>
    /// Resolves the server: the variable, else a container, else an <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <returns>A task that completes when the server accepts connections.</returns>
    public async ValueTask InitializeAsync()
    {
        var fromEnvironment = _environment(ConnectionStringVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            _connectionString = Validate(fromEnvironment);
            Source = SqlServerSource.EnvironmentVariable;
            return;
        }

        if (!_containers.IsDockerAvailable())
            throw new InvalidOperationException(NoSqlServerMessage);

        _container = await StartContainerAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        _connectionString = _container.ConnectionString;
        Source = SqlServerSource.Testcontainers;
    }

    /// <summary>
    /// Creates a uniquely named database for one test class, runs the migrations against it and returns it; dispose it
    /// to drop it. The first call also drops stale test databases left by crashed runs (prefix + age, best effort).
    /// </summary>
    /// <param name="testClassName">The test class (full or simple name); part of the database name.</param>
    /// <param name="migrate">Runs the module's migrations (any tool) against the connection string;
    /// <see langword="null"/> = none.</param>
    /// <param name="cancellationToken">Cancels creation and migration.</param>
    /// <returns>The database, migrated.</returns>
    public async Task<TestDatabase> CreateDatabaseAsync(
        string testClassName,
        Func<string, CancellationToken, Task>? migrate = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(testClassName);
        await DropStaleDatabasesOnceAsync().ConfigureAwait(false);
        try
        {
            return await TestDatabase.CreateAsync(
                ConnectionString,
                TestDatabase.CreateName(testClassName),
                migrate,
                cancellationToken)
                .ConfigureAwait(false);
        }
        catch (SqlException exception)
        {
            throw new InvalidOperationException(
                $"Could not create a test database on the SQL Server from {Source} ({DataSource}): {exception.Message}",
                exception);
        }
    }

    /// <summary>Removes the container of this run, if one was started.</summary>
    /// <returns>A task that completes when the container is gone.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync().ConfigureAwait(false);
    }

    private async Task<IRunningSqlServer> StartContainerAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await _containers.StartAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                if (attempt < ContainerStartAttempts)
                {
                    await _wait(TimeSpan.FromSeconds(5 * attempt), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                throw new InvalidOperationException(
                    $"The Testcontainers SQL Server did not start in {ContainerStartAttempts} attempts; last error: "
                    + $"{exception.Message} "
                    + "On a busy or small host sqlservr exits at start when memory runs out: free memory (fewer "
                        + "parallel builds), "
                    + "or start one SQL Server for all runs and set " + ConnectionStringVariable + " (ADR-0017).",
                    exception);
            }
        }
    }

    private string DataSource => new SqlConnectionStringBuilder(ConnectionString).DataSource;

    private static string Validate(string connectionString)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(builder.DataSource))
                throw new ArgumentException("It names no server.");

            return connectionString;
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                $"{ConnectionStringVariable} is not a valid SQL Server connection string: {exception.Message} "
                + "Expected a server-level connection string, e.g. 'Server=localhost,1433;User "
                    + "ID=sa;Password=...;TrustServerCertificate=True'.",
                exception);
        }
    }

    private Task DropStaleDatabasesOnceAsync()
    {
        lock (_cleanupLock)
        {
            _staleCleanup ??= TestDatabase.DropStaleAsync(
                ConnectionString,
                TestDatabase.NamePrefix,
                TestDatabase.StaleAfter,
                CancellationToken.None);
            return _staleCleanup;
        }
    }
}
