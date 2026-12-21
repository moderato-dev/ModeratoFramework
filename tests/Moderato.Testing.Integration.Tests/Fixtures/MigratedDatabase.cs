namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>A module's database fixture: the migrations are the only thing it adds.</summary>
public sealed class MigratedDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        TestMigrations.RunAsync(connectionString, cancellationToken);
}
