using Moderato.Auditing.Primitives;

namespace Moderato.Modules.Audit.Tests.Fixtures;

internal static class Records
{
    public static AuditRecordedIntegrationEvent Note(
        TimeProvider time,
        string? tenantId = TestTenants.Acme,
        string entityId = "1",
        string? userId = "user-42",
        string action = "created",
        Guid? scopeId = null,
        DateTimeOffset? occurredAt = null,
        string module = NotesModule.ModuleName,
        string? traceId = null,
        string? category = null) => new()
        {
            RecordId = Guid.CreateVersion7(time.GetUtcNow()),
            ScopeId = scopeId ?? Guid.CreateVersion7(time.GetUtcNow()),
            ScopeKey = "audit.notes.written",
            ScopeParameters = new Dictionary<string, AuditWireValue> { ["noteCount"] = new("wholeNumber", "3") },
            TraceId = traceId,
            UserId = userId,
            TenantId = tenantId is null ? null : Guid.Parse(tenantId),
            OccurredAt = occurredAt ?? time.GetUtcNow(),
            Module = module,
            EntityType = "note",
            EntityId = entityId,
            Action = action,
            Category = category ?? (action == "read" ? "read" : "change"),
            Changes = [
                new AuditWireFieldChange("text", null, new AuditWireValue("text", "Hello"), IsValueExcluded: false)
            ],
        };

    public static AuditRecordedIntegrationEvent SignIn(
        TimeProvider time,
        string? accountUserId,
        string? tenantId = TestTenants.Acme,
        Guid? scopeId = null) =>
        Note(time, tenantId, userId: accountUserId, action: "recorded", scopeId: scopeId, category: "security") with
        {
            ScopeKey = "audit.security.signed-in",
            Module = "identity",
            EntityType = accountUserId is null ? null : "user",
            EntityId = accountUserId,
            Changes = [],
        };
}
