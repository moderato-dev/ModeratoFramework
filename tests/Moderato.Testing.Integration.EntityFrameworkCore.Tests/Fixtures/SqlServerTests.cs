using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;

namespace Moderato.Testing.Integration.EntityFrameworkCore.Tests.Fixtures;

/// <summary>
/// The tests that need SQL Server share one <see cref="TestSqlServer"/>. A collection fixture, not an assembly fixture: the fast
/// tests of this project run without SQL Server or Docker.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

/// <summary>Plain ADO.NET: the fixtures build the schema without the code under test.</summary>
internal static class Sql
{
    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant DDL.")]
    public static async Task ExecuteAsync(string connectionString, string statements)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(statements, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
