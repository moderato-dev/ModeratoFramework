using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.Tenants.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests.Fixtures;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class TenantsDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        TenantsMigrations.MigrateUp(connectionString);
        AuditMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}
