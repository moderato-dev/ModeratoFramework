using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests.Fixtures;

/// <summary>
/// The tests that need SQL Server share one <see cref="TestSqlServer"/>. A collection fixture, not an assembly fixture: the fast
/// tests of this project run without SQL Server or Docker.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

/// <summary>One database for the audit module and the audited notes module, migrated as their FluentMigrator migrations would.</summary>
public sealed class AuditDatabase(TestSqlServer sqlServer) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connectionString, "CREATE SCHEMA audit;", cancellationToken);
        await ExecuteAsync(connectionString, AuditTables.CreateScriptV1(), cancellationToken);
        await ExecuteAsync(connectionString, "CREATE SCHEMA notes;", cancellationToken);
        await ExecuteAsync(connectionString, OutboxTables.CreateScriptV1(NotesModule.ModuleName), cancellationToken);
        await ExecuteAsync(connectionString, NotesModule.CreateScript, cancellationToken);
    }

    /// <summary>A scalar over plain ADO.NET: assertions do not go through the code under test.</summary>
    [SuppressMessage("Security", "CA2100", Justification = "Test helper: every caller passes a constant query; values go in parameters.")]
    public async Task<T> ScalarAsync<T>(string query, params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(query, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant DDL or the packages' DDL scripts.")]
    private static async Task ExecuteAsync(string connectionString, string statements, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(statements, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
