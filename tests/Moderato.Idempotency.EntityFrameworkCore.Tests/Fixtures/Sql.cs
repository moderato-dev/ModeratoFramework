using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;

namespace Moderato.Idempotency.EntityFrameworkCore.Tests.Fixtures;

/// <summary>Plain ADO.NET for setup and assertions: the tests check the database without the code under test.</summary>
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

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant DDL or the package's DDL script.")]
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

    /// <summary>
    /// Committed rows only: <c>READPAST</c> skips rows another transaction holds, so an uncommitted insert counts 0.
    /// </summary>
    public static Task<int> CountCommittedAsync(
        string connectionString,
        string table,
        string? where = null,
        params (string Name, object Value)[] parameters) =>
        ScalarAsync<int>(connectionString, $"SELECT COUNT(*) FROM {table} WITH (READPAST){(where is null
            ? string.Empty
            : " WHERE " + where)}", parameters);
}
