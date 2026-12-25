using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.Platform.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Platform.Tests.Fixtures;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class PlatformDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        PlatformMigrations.MigrateUp(connectionString);
        AuditMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}
