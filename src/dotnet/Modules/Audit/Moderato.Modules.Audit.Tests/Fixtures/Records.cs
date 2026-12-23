using Moderato.Auditing.Primitives;

namespace Moderato.Modules.Audit.Tests.Fixtures;

/// <summary>Audit records as the notes module publishes them; every call a new record ID.</summary>
internal static class Records
{
    public static AuditRecordedIntegrationEvent Note(
        TimeProvider time,
        string? tenantId = "acme",
        string entityId = "1",
        string? userId = "user-42",
        string action = "created",
        Guid? scopeId = null,
        DateTimeOffset? occurredAt = null,
        string module = NotesModule.ModuleName,
        string? traceId = null) => new()
        {
            RecordId = Guid.CreateVersion7(time.GetUtcNow()),
            ScopeId = scopeId ?? Guid.CreateVersion7(time.GetUtcNow()),
            ScopeKey = "audit.notes.written",
            ScopeParameters = new Dictionary<string, AuditWireValue> { ["noteCount"] = new("wholeNumber", "3") },
            TraceId = traceId,
            UserId = userId,
            TenantId = tenantId,
            OccurredAt = occurredAt ?? time.GetUtcNow(),
            Module = module,
            EntityType = "note",
            EntityId = entityId,
            Action = action,
            Changes = [
                new AuditWireFieldChange("text", null, new AuditWireValue("text", "Hello"), IsValueExcluded: false)
            ],
        };
}
