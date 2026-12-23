namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>The test module on its own migrated database, no app.</summary>
public sealed class TestModuleHost(
    TestSqlServer sqlServer
) : ModuleFixture<TestModule>(sqlServer)
{
    public const string ConnectionName = "TestModule";

    protected override string ConnectionStringName => ConnectionName;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        TestMigrations.RunAsync(connectionString, cancellationToken);

    protected override void ConfigureHost(ModuleHostBuilder builder) => builder.WithTenants(TestTenants.Acme);
}
