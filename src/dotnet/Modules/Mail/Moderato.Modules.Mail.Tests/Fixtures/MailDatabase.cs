using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.Modules.Mail.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Mail.Tests.Fixtures;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class MailDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        MailMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant statements.")]
    public async Task<IReadOnlyList<string>> ReadRowsAsync(string query)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(query, connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetValue(i))));
        }

        return rows;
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
