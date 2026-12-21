using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace Payments.IntegrationTests.Fixtures;

/// <summary>
/// A row of <c>payments.OutboxMessages</c> (pending: the relay deletes what it sent, so read before relaying).
/// </summary>
public sealed record OutboxRow(Guid MessageId, string Type, string Body, string Headers, string? PartitionKey)
{
    public JsonElement BodyJson => JsonElement.Parse(Body);

    public IReadOnlyDictionary<string, string> HeaderValues =>
        (JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Headers) ?? []).ToDictionary(
            h => h.Key,
            h => h.Value.ToString(),
            StringComparer.OrdinalIgnoreCase);
}

/// <summary>Reads the module's tables directly, for what HTTP does not show (the outbox).</summary>
public static class PaymentsTables
{
    public static async Task<IReadOnlyList<OutboxRow>> ReadOutboxAsync(
        string connectionString,
        string? partitionKey = null)
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT MessageId, Type, Body, Headers, PartitionKey FROM payments.OutboxMessages " +
            "WHERE @partitionKey IS NULL OR PartitionKey = @partitionKey ORDER BY Sequence";
        command.Parameters.AddWithValue("@partitionKey", (object?)partitionKey ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var rows = new List<OutboxRow>();
        while (await reader.ReadAsync(cancellation))
            rows.Add(new OutboxRow(
                reader.GetGuid(0),
                reader.GetString(1),
                Encoding.UTF8.GetString((byte[])reader[2]),
                reader.GetString(3),
                await reader.IsDBNullAsync(4, cancellation) ? null : reader.GetString(4)));
        return rows;
    }
}
