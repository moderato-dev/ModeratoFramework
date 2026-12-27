using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Infrastructure.Database;

internal sealed class AuditRecordStore(
    AuditDbContext db
) : IAuditRecordStore
{
    public Task<bool> ContainsAsync(AuditRecordedIntegrationEvent record, CancellationToken cancellationToken) =>
        db.Records.AnyAsync(
            r => r.RecordId == record.RecordId && r.OccurredAt == record.OccurredAt,
            cancellationToken);

    public async Task AddAsync(AuditRecordedIntegrationEvent record, CancellationToken cancellationToken)
    {
        db.Records.Add(ToRow(record));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);   // the inbox row commits with it
    }

    private static AuditRecordRow ToRow(AuditRecordedIntegrationEvent record) => new()
    {
        RecordId = record.RecordId,
        TenantId = record.TenantId,
        ScopeId = record.ScopeId,
        ParentScopeId = record.ParentScopeId,
        ScopeKey = record.ScopeKey,
        Category = record.Category,
        ScopeParameters = JsonSerializer.Serialize(record.ScopeParameters, JsonSerializerOptions.Web),
        TraceId = record.TraceId,
        UserId = record.UserId,
        SystemActor = record.SystemActor,
        TriggeredByUserId = record.TriggeredByUserId,
        Application = record.Application,
        Channel = record.Channel,
        UnitId = record.UnitId,
        ActingForUserId = record.ActingForUserId,
        SessionId = record.SessionId,
        OccurredAt = record.OccurredAt,
        Module = record.Module,
        EntityType = record.EntityType,
        EntityId = record.EntityId,
        Action = record.Action,
        EventKey = record.EventKey,
        Changes = JsonSerializer.Serialize(record.Changes, JsonSerializerOptions.Web),
        Extensions = record.Extensions.Count == 0
            ? null
            : JsonSerializer.Serialize(record.Extensions, JsonSerializerOptions.Web),
    };
}
