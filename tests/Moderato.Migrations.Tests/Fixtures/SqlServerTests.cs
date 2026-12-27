using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.Testing.Integration;

namespace Moderato.Migrations.Tests.Fixtures;

/// <summary>
/// The tests that need SQL Server share one <see cref="TestSqlServer"/>. A collection fixture, not an assembly fixture:
/// the fast tests of this project run without SQL Server or Docker.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

/// <summary>A database without a schema: the test runs the migrations.</summary>
public sealed class EmptyDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer);

/// <summary>Plain ADO.NET for the assertions: the tests check the database without the code under test.</summary>
internal static class Sql
{
    [SuppressMessage("Security", "CA2100", Justification = "Test helper: every caller passes a constant query.")]
    public static async Task<T> ScalarAsync<T>(string connectionString, string query)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(query, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant statements or the DDL under test.")]
    public static async Task ExecuteAsync(string connectionString, string statements)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(statements, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
