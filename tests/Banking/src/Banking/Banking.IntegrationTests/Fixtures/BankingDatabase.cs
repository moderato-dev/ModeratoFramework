using System.Text.Json;
using Banking.Domain.Shared;
using Moderato.Auditing.Primitives;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Fixtures;

internal static class BankingDatabase
{
    public sealed record AuditRow(
        string EntityType,
        string EntityId,
        string Action,
        string ScopeKey,
        Guid? ParentScopeId,
        JsonElement ScopeParameters,
        JsonElement Changes,
        string? UserId,
        string? TenantId
    );

    public static async Task<IReadOnlyList<AuditRow>> ReadAuditTrailAsync(TestDatabase database, string entityId)
    {
        var messages = await database.ReadOutboxAsync(
            BankingNames.Module,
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
                body.TryGetProperty("parentScopeId", out var parent) && parent.ValueKind != JsonValueKind.Null
                    ? parent.GetGuid()
                    : null,
                body.GetProperty("scopeParameters"),
                body.GetProperty("changes"),
                body.TryGetProperty("userId", out var user) ? user.GetString() : null,
                body.TryGetProperty("tenantId", out var tenant) ? tenant.GetString() : null))];
    }
}
