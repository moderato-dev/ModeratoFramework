using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>Reads the framework tables the HTTP API does not show: the outbox and the audit trail.</summary>
internal static class BankingTables
{
    public sealed record OutboxRow(string Type, string Source, IReadOnlyDictionary<string, string> Headers, JsonElement Body);

    public sealed record AuditRow(string EntityType, string EntityId, string Action, string ScopeKey, JsonElement ScopeParameters, JsonElement Changes, string? UserId, string? TenantId);

    public static async Task<IReadOnlyList<OutboxRow>> ReadOutboxAsync(string connectionString, string type)
    {
        var rows = new List<OutboxRow>();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand("SELECT [Type], [Source], [Headers], [Body] FROM banking.OutboxMessages WHERE [Type] = @type ORDER BY [Sequence]", connection);
        command.Parameters.AddWithValue("@type", type);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new OutboxRow(
                reader.GetString(0), reader.GetString(1),
                JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(2))!,
                JsonElement.Parse((byte[])reader[3])));
        }

        return rows;
    }

    public static async Task<IReadOnlyList<AuditRow>> ReadAuditTrailAsync(string connectionString, string entityId)
    {
        var rows = new List<AuditRow>();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "SELECT EntityType, EntityId, Action, ScopeKey, ScopeParameters, Changes, UserId, TenantId FROM audit.AuditRecords WHERE EntityId = @id ORDER BY Sequence",
            connection);
        command.Parameters.AddWithValue("@id", entityId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new AuditRow(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                JsonElement.Parse(reader.GetString(4)), JsonElement.Parse(reader.GetString(5)),
                await reader.IsDBNullAsync(6, TestContext.Current.CancellationToken) ? null : reader.GetString(6),
                await reader.IsDBNullAsync(7, TestContext.Current.CancellationToken) ? null : reader.GetString(7)));
        }

        return rows;
    }
}
