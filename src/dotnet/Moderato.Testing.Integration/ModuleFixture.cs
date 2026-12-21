using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.InMemory;
using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// A class fixture that hosts one module without an app (<see cref="ModuleHostBuilder"/>) on its own test database:
/// creates and migrates the database (<see cref="DatabaseFixture"/>; override <c>MigrateAsync</c> with the module's own
/// migrations, e.g. <c>BankingMigrations.MigrateUp(connectionString)</c>), points the module's connection string at it,
/// applies <see cref="ConfigureHost"/> (fakes for ports, settings, tenants) and starts the host, so startup errors fail
/// the fixture.
/// </summary>
/// <typeparam name="TModule">The module under test.</typeparam>
/// <param name="sqlServer">The SQL Server of the test run.</param>
public abstract class ModuleFixture<TModule>(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
    where TModule : class, Moderato.Modularity.IModule, new()
{
    private ModuleHost? _host;

    /// <summary>The started host. Use the fixture's members for the common cases.</summary>
    public ModuleHost Host => _host ?? throw new InvalidOperationException(
        $"{GetType().Name} is not initialized: use it as a class fixture (IClassFixture<{GetType().Name}>).");

    /// <summary>The host's clock.</summary>
    public FakeTimeProvider Time => Host.Time;

    /// <summary>The host's services.</summary>
    public IServiceProvider Services => Host.Services;

    /// <summary>The host's in-memory job adapter.</summary>
    public InMemoryJobs Jobs => Host.Jobs;

    /// <summary>
    /// The name of the connection string the module reads (<c>ConnectionStrings:{name}</c>); it gets the test database.
    /// </summary>
    protected abstract string ConnectionStringName { get; }

    /// <summary>
    /// Other connection string names the module reads that get the test database too (one database, one schema per
    /// module). Default: none.
    /// </summary>
    protected virtual IReadOnlyCollection<string> OtherConnectionStringNames => [];

    /// <summary>One relay pass (<see cref="ModuleHost.RelayAsync"/>).</summary>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The number of messages relayed.</returns>
    public Task<int> RelayAsync(CancellationToken cancellationToken) => Host.RelayAsync(cancellationToken);

    /// <summary>Creates a client signed in as the user built from <see cref="TestUser.Default"/>.</summary>
    /// <param name="user">Describes the user.</param>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateClientAs(Func<TestUser, TestUser> user) => Host.CreateClientAs(user);

    /// <summary>Creates a client signed in as <paramref name="user"/>.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateClientAs(TestUser user) => Host.CreateClientAs(user);

    /// <summary>Creates a client without a user.</summary>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateAnonymousClient() => Host.CreateAnonymousClient();

    /// <summary>Creates and migrates the database, then configures and starts the host.</summary>
    /// <returns>A task that completes when the host runs.</returns>
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync().ConfigureAwait(false);
        var builder = ModuleHostBuilder.For<TModule>();
        foreach (var name in OtherConnectionStringNames.Append(ConnectionStringName))
            builder.WithConnectionString(name, Database.ConnectionString);
        ConfigureHost(builder);
        _host = await builder.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Adds settings, tenants and fakes for ports before the host starts. Default: nothing.</summary>
    /// <param name="builder">The builder, already pointing at the test database.</param>
    protected virtual void ConfigureHost(ModuleHostBuilder builder)
    {
    }

    /// <summary>Stops the host, then drops the database.</summary>
    /// <returns>A task that completes when both are gone.</returns>
    protected override async ValueTask DisposeAsyncCore()
    {
        if (_host is not null)
            await _host.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
