using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// A class fixture with its own database: created and migrated before the first test of the class, dropped after the
/// last. Derive to run the module's migrations (<see cref="MigrateAsync"/>); xUnit passes the
/// <see cref="TestSqlServer"/> assembly fixture to the constructor. Tests of one class share the database, so each test
/// creates the rows it needs (see <see cref="TestData"/>); a test that asserts on whole tables calls
/// <see cref="TestDatabase.ResetAsync"/> first.
/// </summary>
/// <param name="sqlServer">The SQL Server of the test run.</param>
public class DatabaseFixture(
    TestSqlServer sqlServer
) : IAsyncLifetime
{
    private TestDatabase? _database;

    /// <summary>The database of this test class.</summary>
    public TestDatabase Database => _database ?? throw new InvalidOperationException(
        $"{GetType().Name} is not initialized: use it as a class fixture (IClassFixture<{GetType().Name}>).");

    /// <summary>Creates the database, named after the test class, and migrates it.</summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public virtual async ValueTask InitializeAsync()
    {
        var testClass = TestContext.Current.TestClass?.TestClassName ?? GetType().Name;
        _database = await sqlServer.CreateDatabaseAsync(
            testClass,
            MigrateAsync,
            TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Drops the database.</summary>
    /// <returns>A task that completes when the database is gone.</returns>
    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Runs the module's migrations against the fresh database (FluentMigrator, EF Core, scripts: any tool). Default:
    /// none, for a host that migrates on startup.
    /// </summary>
    /// <param name="connectionString">The connection string of the test database.</param>
    /// <param name="cancellationToken">Cancels the migration.</param>
    /// <returns>A task that completes when the schema is up to date.</returns>
    protected virtual Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <summary>Releases what this fixture holds; overrides call the base last.</summary>
    /// <returns>A task that completes when everything is released.</returns>
    protected virtual async ValueTask DisposeAsyncCore()
    {
        if (_database is not null)
            await _database.DisposeAsync().ConfigureAwait(false);
    }
}
