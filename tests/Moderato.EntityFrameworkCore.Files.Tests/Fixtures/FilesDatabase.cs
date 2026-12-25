using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Files.Tests.Fixtures;

// A collection fixture, not an assembly fixture: the fast tests of this project run without SQL Server or Docker.
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class FilesDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant statements and DDL scripts.")]
    public static async Task ExecuteAsync(
        string connectionString,
        string statements,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(statements, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        foreach (var schema in new[] { EventsModule.ModuleName, FilesModule.ModuleName })
        {
            await ExecuteAsync(connectionString, $"CREATE SCHEMA {schema};", cancellationToken);
            await ExecuteAsync(connectionString, OutboxTableScripts.CreateV1(schema), cancellationToken);
            await ExecuteAsync(connectionString, FileTableScripts.CreateV1(schema), cancellationToken);
        }

        await ExecuteAsync(connectionString, EventsModule.CreateScript, cancellationToken);
    }
}
