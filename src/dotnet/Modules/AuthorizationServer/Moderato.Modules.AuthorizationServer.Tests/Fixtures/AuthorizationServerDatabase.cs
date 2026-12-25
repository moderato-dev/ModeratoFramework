using Moderato.Modules.AuthorizationServer.Migrations;

namespace Moderato.Modules.AuthorizationServer.Tests;

// A collection fixture, not an assembly fixture: the fast tests run without SQL Server.
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public class AuthorizationServerDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        AuthorizationServerMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}

// One app with the default settings for all tests of a class: each test connects a user of its own.
public sealed class ConnectAppFixture(
    TestSqlServer sqlServer
) : AuthorizationServerDatabase(sqlServer)
{
    private ConnectApp? _app;

    internal ConnectApp App => _app ?? throw new InvalidOperationException("The app has not started.");

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        _app = await ConnectApp.StartAsync(this);
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
