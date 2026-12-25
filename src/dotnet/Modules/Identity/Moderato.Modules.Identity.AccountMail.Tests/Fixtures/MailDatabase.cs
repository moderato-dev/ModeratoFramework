using Moderato.Modules.Identity.Migrations;

namespace Moderato.Modules.Identity.AccountMail.Tests;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class MailDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: false);
        return Task.CompletedTask;
    }
}
