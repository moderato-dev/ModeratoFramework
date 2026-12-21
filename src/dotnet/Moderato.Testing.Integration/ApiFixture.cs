using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.InMemory;

namespace Moderato.Testing.Integration;

/// <summary>
/// A class fixture that hosts the app on its own test database: creates and migrates the database
/// (<see cref="DatabaseFixture"/>), points the app's connection string at it, applies <see cref="ConfigureFactory"/>
/// (fakes for ports, settings) and starts the app, so startup errors fail the fixture instead of the first test.
/// </summary>
/// <typeparam name="TEntryPoint">A type in the app's entry assembly, usually <c>Program</c>.</typeparam>
/// <param name="sqlServer">The SQL Server of the test run.</param>
public abstract class ApiFixture<TEntryPoint>(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
    where TEntryPoint : class
{
    private ModeratoWebApplicationFactory<TEntryPoint>? _factory;

    /// <summary>
    /// The started app. For a variant with other services: <c>Factory.WithWebHostBuilder(...)</c> (a separate app, same
    /// database).
    /// </summary>
    public ModeratoWebApplicationFactory<TEntryPoint> Factory => _factory ?? throw new InvalidOperationException(
        $"{GetType().Name} is not initialized: use it as a class fixture (IClassFixture<{GetType().Name}>).");

    /// <summary>The app's clock (<see cref="ModeratoWebApplicationFactory{TEntryPoint}.Time"/>).</summary>
    public FakeTimeProvider Time => Factory.Time;

    /// <summary>
    /// The app's services (<see cref="ModeratoWebApplicationFactory{TEntryPoint}"/>.<c>Services</c>).
    /// </summary>
    public IServiceProvider Services => Factory.Services;

    /// <summary>
    /// The app's in-memory job adapter (<see cref="ModeratoWebApplicationFactory{TEntryPoint}.Jobs"/>).
    /// </summary>
    public InMemoryJobs Jobs => Factory.Jobs;

    /// <summary>
    /// The name of the connection string the app reads (<c>ConnectionStrings:{name}</c>); it gets the test database.
    /// </summary>
    protected abstract string ConnectionStringName { get; }

    /// <summary>
    /// Other connection string names of the host that get the test database too (one database, one schema per module),
    /// e.g. the audit module's. The app gets them, and so does <see cref="MigrationConfiguration"/>. Default: none.
    /// </summary>
    protected virtual IReadOnlyCollection<string> OtherConnectionStringNames => [];

    /// <summary>One relay pass (<see cref="ModeratoWebApplicationFactory{TEntryPoint}.RelayAsync"/>).</summary>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The number of messages relayed.</returns>
    public Task<int> RelayAsync(CancellationToken cancellationToken) => Factory.RelayAsync(cancellationToken);

    /// <summary>
    /// The configuration for the app's Migrator steps (<c>ModeratoMigrator.MigrateAsync(configuration,
    /// DatabaseMigrations.Configure, ct)</c>), so the fixture migrates every module the host installs, not only its
    /// own: <see cref="ConnectionStringName"/> and every <see cref="OtherConnectionStringNames"/> point at
    /// <paramref name="connectionString"/>, plus <paramref name="settings"/> (e.g. the jobs adapter the command
    /// installs a schema for).
    /// <code>protected override Task MigrateAsync(string connectionString, CancellationToken ct) =&gt;
    ///     ModeratoMigrator.MigrateAsync(MigrationConfiguration(connectionString), DatabaseMigrations.Configure,
    /// ct);</code>
    /// </summary>
    /// <param name="connectionString">The test database (<see cref="DatabaseFixture.MigrateAsync"/>'s
    /// argument).</param>
    /// <param name="settings">More settings the command reads; keys with <c>:</c> separators.</param>
    /// <returns>An in-memory configuration.</returns>
    protected IConfiguration MigrationConfiguration(
        string connectionString,
        IReadOnlyDictionary<string, string?>? settings = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var values = new Dictionary<string, string?>(
            settings ?? new Dictionary<string, string?>(),
            StringComparer.OrdinalIgnoreCase);
        foreach (var name in OtherConnectionStringNames.Append(ConnectionStringName))
            values[$"ConnectionStrings:{name}"] = connectionString;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>Creates a client signed in as the user built from <see cref="TestUser.Default"/>.</summary>
    /// <param name="user">Describes the user: <c>user =>
    /// user.WithId("u1").InTenant("acme").WithPermissions("accounts.open")</c>.</param>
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
            foreach (var name in OtherConnectionStringNames.Append(ConnectionStringName))
                factory.WithConnectionString(name, Database.ConnectionString);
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
        if (_factory is not null)
            await _factory.DisposeAsync().ConfigureAwait(false);
        await base.DisposeAsyncCore().ConfigureAwait(false);
    }
}
