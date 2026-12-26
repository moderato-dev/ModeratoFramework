using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.Migrations;
using Moderato.Modules.Audit.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests.Fixtures;

// A collection fixture, not an assembly fixture: the fast tests of this project run without SQL Server or Docker.
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class AuditDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        AuditMigrations.MigrateUp(connectionString);
        await Sql.ExecuteAsync(connectionString, "CREATE SCHEMA notes;", cancellationToken);
        await Sql.ExecuteAsync(
            connectionString,
            OutboxTableScripts.CreateV1(NotesModule.ModuleName),
            cancellationToken);
        await Sql.ExecuteAsync(connectionString, NotesModule.CreateScript, cancellationToken);
    }

    public Task<T> ScalarAsync<T>(string query, params (string Name, object Value)[] parameters) =>
        Sql.ScalarAsync<T>(ConnectionString, query, parameters);
}

internal static class Sql
{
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

    [SuppressMessage(
        "Security",
        "CA2100",
        Justification = "Test helper: every caller passes a constant query; values go in parameters.")]
    public static async Task<T> ScalarAsync<T>(
        string connectionString,
        string query,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(query, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
