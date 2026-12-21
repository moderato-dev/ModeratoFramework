using System.Text.Json;
using Banking.Domain.Shared;
using Moderato.Auditing.Primitives;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>
/// Reads the audit trail of an entity from the module's outbox: the module publishes one audit-recorded message per
/// record (the audit module that stores them is not installed in a module host; its storage is tested in the app's
/// FlowTests). Read before <c>RelayAsync</c>: the relay deletes what it sends.
/// </summary>
internal static class BankingDatabase
{
    public sealed record AuditRow(
        string EntityType,
        string EntityId,
        string Action,
        string ScopeKey,
        JsonElement ScopeParameters,
        JsonElement Changes,
        string? UserId,
        string? TenantId);

    public static async Task<IReadOnlyList<AuditRow>> ReadAuditTrailAsync(TestDatabase database, string entityId)
    {
        var messages = await database.ReadOutboxAsync(
            BankingNames.Schema,
            AuditRecordedIntegrationEvent.MessageTypeOf(BankingNames.Module),
            TestContext.Current.CancellationToken);
        return [.. messages
            .Select(m => m.Body)
            .Where(body => body.GetProperty("entityId").GetString() == entityId)
            .Select(body => new AuditRow(
                body.GetProperty("entityType").GetString()!,
                entityId,
                body.GetProperty("action").GetString()!,
                body.GetProperty("scopeKey").GetString()!,
                body.GetProperty("scopeParameters"),
                body.GetProperty("changes"),
                body.TryGetProperty("userId", out var user) ? user.GetString() : null,
                body.TryGetProperty("tenantId", out var tenant) ? tenant.GetString() : null))];
    }
}
