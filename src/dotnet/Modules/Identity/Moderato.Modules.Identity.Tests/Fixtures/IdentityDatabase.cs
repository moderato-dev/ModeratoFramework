using Moderato.Modules.Files.Migrations;
using Moderato.Modules.Identity.Migrations;
using Moderato.Modules.Tenants.Migrations;

namespace Moderato.Modules.Identity.Tests;

// A collection fixture, not an assembly fixture: the fast tests run without SQL Server.
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class IdentityDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: false);
        return Task.CompletedTask;
    }
}

public sealed class AccountDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: false);
        FilesMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}

public sealed class SignUpDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: true);
        TenantsMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}

public sealed class PerTenantIdentityDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: true);
        return Task.CompletedTask;
    }
}
