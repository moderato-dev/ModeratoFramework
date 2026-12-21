using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>A row of <c>reservations.OutboxMessages</c> (pending: the relay is off until a test runs it).</summary>
public sealed record OutboxRow(
    Guid MessageId,
    string Type,
    string Source,
    DateTimeOffset OccurredAt,
    string Body,
    string Headers,
    string? PartitionKey)
{
    public JsonElement BodyJson => JsonElement.Parse(Body);

    public IReadOnlyDictionary<string, string> HeaderValues =>
        (JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Headers) ?? []).ToDictionary(
            h => h.Key,
            h => h.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Reads the module's tables directly, for what HTTP does not show (outbox, audit records waiting in it).
/// </summary>
public static class ReservationsTables
{
    public static async Task<IReadOnlyList<OutboxRow>> ReadOutboxAsync(
        string connectionString,
        string? partitionKey = null,
        string schema = "reservations")
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        if (schema == "catalog")
        {
            command.CommandText = "SELECT MessageId, Type, Source, OccurredAt, Body, Headers, PartitionKey FROM "
                + "catalog.OutboxMessages " +
                "WHERE @partitionKey IS NULL OR PartitionKey = @partitionKey ORDER BY Sequence";
        }
        else
        {
            command.CommandText = "SELECT MessageId, Type, Source, OccurredAt, Body, Headers, PartitionKey FROM "
                + "reservations.OutboxMessages " +
                "WHERE @partitionKey IS NULL OR PartitionKey = @partitionKey ORDER BY Sequence";
        }
        command.Parameters.AddWithValue("@partitionKey", (object?)partitionKey ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<OutboxRow>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            rows.Add(new OutboxRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetDateTimeOffset(3),
                Encoding.UTF8.GetString((byte[])reader[4]),
                reader.GetString(5),
                await reader.IsDBNullAsync(6, TestContext.Current.CancellationToken) ? null : reader.GetString(6)));
        return rows;
    }
}
