using Microsoft.Data.SqlClient;
using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.NotificationTemplates.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.Modules.NotificationTemplates.Tests.Fixtures;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class NotificationTemplatesDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        NotificationTemplatesMigrations.MigrateUp(connectionString);
        AuditMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    public async Task ClearAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM [notificationTemplates].[TemplateTextVersions]; "
            + "DELETE FROM [notificationTemplates].[OutboxMessages]; DELETE FROM [audit].[AuditRecords]";
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
