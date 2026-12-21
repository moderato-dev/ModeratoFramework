using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>A pending outbox row (the relay deletes what it sent: read before relaying).</summary>
public sealed record OutboxRow(
    Guid MessageId,
    string Type,
    string Source,
    DateTimeOffset OccurredAt,
    string Body,
    string Headers,
    string? PartitionKey)
{
    /// <summary>The row as the transport hands it to a subscriber.</summary>
    public MessageEnvelope ToEnvelope() => new()
    {
        MessageId = MessageId,
        Type = Type,
        Source = Source,
        OccurredAt = OccurredAt,
        Body = Encoding.UTF8.GetBytes(Body),
        Headers = (JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Headers) ?? []).ToDictionary(
            h => h.Key,
            h => h.Value.ToString()),
        PartitionKey = PartitionKey,
    };
}

/// <summary>Reads a module's outbox directly and delivers a row again, as a transport redelivering it would.</summary>
public static class OutboxTables
{
    public static async Task<IReadOnlyList<OutboxRow>> ReadAsync(
        string connectionString,
        string schema,
        string partitionKey)
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellation);
        await using var command = connection.CreateCommand();
        if (schema == "payments")
            command.CommandText = "SELECT MessageId, Type, Source, OccurredAt, Body, Headers, PartitionKey FROM "
                + "payments.OutboxMessages WHERE PartitionKey = @key ORDER BY Sequence";
        else if (schema == "reservations")
            command.CommandText = "SELECT MessageId, Type, Source, OccurredAt, Body, Headers, PartitionKey FROM "
                + "reservations.OutboxMessages WHERE PartitionKey = @key ORDER BY Sequence";
        else
            throw new ArgumentOutOfRangeException(nameof(schema), schema, "No such module.");
        command.Parameters.AddWithValue("@key", partitionKey);
        await using var reader = await command.ExecuteReaderAsync(cancellation);
        var rows = new List<OutboxRow>();
        while (await reader.ReadAsync(cancellation))
            rows.Add(new OutboxRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetDateTimeOffset(3),
                Encoding.UTF8.GetString((byte[])reader[4]),
                reader.GetString(5),
                reader.GetString(6)));
        return rows;
    }

    /// <summary>
    /// Delivers the row to <paramref name="subscription"/> (<c>&lt;module&gt;.&lt;type&gt;</c>) through the message
    /// pump.
    /// </summary>
    public static Task<DeliveryResult> DeliverAsync(
        this TicketingApi api,
        string subscription,
        OutboxRow row,
        int deliveryCount) =>
        api.Factory.Services.GetRequiredService<IMessagePump>().DeliverAsync(
            subscription,
            row.ToEnvelope(),
            deliveryCount,
            TestContext.Current.CancellationToken);
}
