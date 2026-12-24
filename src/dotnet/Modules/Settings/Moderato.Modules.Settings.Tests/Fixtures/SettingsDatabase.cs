using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.Modules.Settings.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Settings.Tests.Fixtures;

// A collection fixture, not an assembly fixture: the fast tests of this project run without SQL Server or Docker.
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class SettingsDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        SettingsMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant statements.")]
    public async Task ExecuteAsync(string statement)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(statement, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
