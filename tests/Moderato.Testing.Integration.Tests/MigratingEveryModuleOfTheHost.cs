using Microsoft.Extensions.Configuration;
using Moderato.Testing.Integration.TestApp;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

/// <summary>
/// The host installs every module, so every fixture migrates every module: through the app's Migrator code
/// (<c>ModeratoMigrator.MigrateAsync(configuration, DatabaseMigrations.Configure, ct)</c>), fed the configuration the
/// fixture builds for the test database.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingEveryModuleOfTheHost(
    WholeHostApi api
) : IClassFixture<WholeHostApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void The_migration_configuration_points_every_connection_string_of_the_host_at_the_test_database()
    {
        Assert.Equal(
            api.Database.ConnectionString,
            api.MigratedWith!.GetConnectionString(TestAppSettings.ConnectionStringName));
        Assert.Equal(
            api.Database.ConnectionString,
            api.MigratedWith!.GetConnectionString(WholeHostApi.AuditConnectionStringName));
    }

    [Fact]
    public void The_migration_configuration_carries_the_settings_the_Migrator_reads()
    {
        Assert.Equal("Hangfire", api.MigratedWith!["Moderato:Migrations:Example"]);
    }

    [Fact]
    public async Task The_app_gets_the_test_database_under_every_connection_string_name_too()
    {
        using var client = api.CreateAnonymousClient();

        var seen = await client.GetStringAsync(
            new Uri($"/settings/connection-strings/{WholeHostApi.AuditConnectionStringName}", UriKind.Relative),
            Cancellation);

        Assert.Equal(api.Database.ConnectionString, seen);
    }
}

/// <summary>A host with two connection string names (the modules' and the audit module's) on one database.</summary>
public sealed class WholeHostApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public const string AuditConnectionStringName = "Audit";

    public IConfiguration? MigratedWith { get; private set; }

    protected override string ConnectionStringName => TestAppSettings.ConnectionStringName;

    protected override IReadOnlyCollection<string> OtherConnectionStringNames => [AuditConnectionStringName];

    /// <summary>What the Migrator's <c>ModeratoMigrator.MigrateAsync(configuration, ...)</c> gets.</summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        MigratedWith = MigrationConfiguration(
            connectionString,
            new Dictionary<string, string?> { ["Moderato:Migrations:Example"] = "Hangfire" });
        return TestMigrations.RunAsync(MigratedWith.GetConnectionString(ConnectionStringName)!, cancellationToken);
    }
}
