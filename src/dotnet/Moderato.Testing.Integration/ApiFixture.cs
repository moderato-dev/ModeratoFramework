using Microsoft.Extensions.Time.Testing;

namespace Moderato.Testing.Integration;

/// <summary>
/// A class fixture that hosts the app on its own test database: creates and migrates the database (<see cref="DatabaseFixture"/>),
/// points the app's connection string at it, applies <see cref="ConfigureFactory"/> (fakes for ports, settings) and starts
/// the app, so startup errors fail the fixture instead of the first test.
/// </summary>
/// <typeparam name="TEntryPoint">A type in the app's entry assembly, usually <c>Program</c>.</typeparam>
/// <param name="sqlServer">The SQL Server of the test run.</param>
public abstract class ApiFixture<TEntryPoint>(TestSqlServer sqlServer) : DatabaseFixture(sqlServer)
    where TEntryPoint : class
{
    private ModeratoWebApplicationFactory<TEntryPoint>? _factory;

    /// <summary>The started app. For a variant with other services: <c>Factory.WithWebHostBuilder(...)</c> (a separate app, same database).</summary>
    public ModeratoWebApplicationFactory<TEntryPoint> Factory => _factory ?? throw new InvalidOperationException(
        $"{GetType().Name} is not initialized: use it as a class fixture (IClassFixture<{GetType().Name}>).");

    /// <summary>The app's clock (<see cref="ModeratoWebApplicationFactory{TEntryPoint}.Time"/>).</summary>
    public FakeTimeProvider Time => Factory.Time;

    /// <summary>The name of the connection string the app reads (<c>ConnectionStrings:{name}</c>); it gets the test database.</summary>
    protected abstract string ConnectionStringName { get; }

    /// <summary>Creates a client signed in as the user built from <see cref="TestUser.Default"/>.</summary>
    /// <param name="user">Describes the user: <c>user => user.WithId("u1").InTenant("acme").WithPermissions("accounts.open")</c>.</param>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateClientAs(Func<TestUser, TestUser> user) => Factory.CreateClientAs(user);

    /// <summary>Creates a client signed in as <paramref name="user"/>.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateClientAs(TestUser user) => Factory.CreateClientAs(user);

    /// <summary>Creates a client without a user.</summary>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateAnonymousClient() => Factory.CreateAnonymousClient();

    /// <summary>Creates and migrates the database, then configures and starts the app.</summary>
    /// <returns>A task that completes when the app runs.</returns>
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync().ConfigureAwait(false);
        var factory = new ModeratoWebApplicationFactory<TEntryPoint>();
        try
        {
            factory.WithConnectionString(ConnectionStringName, Database.ConnectionString);
            ConfigureFactory(factory);
            factory.StartServer();
            _factory = factory;
        }
        catch
        {
            await factory.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Adds settings and fakes for ports before the app starts. Default: nothing.</summary>
    /// <param name="factory">The factory, already pointing at the test database.</param>
    protected virtual void ConfigureFactory(ModeratoWebApplicationFactory<TEntryPoint> factory)
    {
    }

    /// <summary>Stops the app, then drops the database.</summary>
    /// <returns>A task that completes when both are gone.</returns>
    protected override async ValueTask DisposeAsyncCore()
    {
        if (_factory is not null) await _factory.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
