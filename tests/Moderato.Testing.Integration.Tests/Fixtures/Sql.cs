using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;

namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>Plain ADO.NET for the assertions: the tests check the database without the code under test.</summary>
internal static class Sql
{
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

    public static Task ExecuteAsync(string connectionString, string statements) =>
        ScalarAsync<object>(connectionString, statements + "; SELECT 0;");

    public static async Task<bool> DatabaseExistsAsync(TestSqlServer server, string name) =>
        await ScalarAsync<int>(
            server.ConnectionString,
            "SELECT COUNT(*) FROM sys.databases WHERE name = @name",
            ("@name", name)) == 1;

    public static Task<int> CountDatabasesAsync(TestSqlServer server, string prefix) =>
        ScalarAsync<int>(
            server.ConnectionString,
            "SELECT COUNT(*) FROM sys.databases WHERE LEFT(name, LEN(@prefix)) = @prefix",
            ("@prefix", prefix));
}
