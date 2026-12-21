using Moderato.Testing.Integration.TestApp;

namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>A module's host fixture: connection string name, migrations, fakes for ports.</summary>
public sealed class TestAppApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public const string FakeGreeting = "Hello from the fixture's fake";

    protected override string ConnectionStringName => TestAppSettings.ConnectionStringName;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        TestMigrations.RunAsync(connectionString, cancellationToken);

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) =>
        factory.ReplaceService<IGreeter>(new FakeGreeter(FakeGreeting));
}
