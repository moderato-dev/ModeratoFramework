using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit.Infrastructure;

internal sealed class AuditRecordReadStore(
    AuditDbContext db,
    ITenantContext? tenantContext
) : IAuditRecordReadStore
{
    public async Task<PagedResult<AuditRecordItem>> SearchAsync(
        AuditRecordsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var tenantId = tenantContext?.TenantId?.Value;
        var page = await db.Records.AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .WhereIf(query.Module is not null, r => r.Module == query.Module)
            .WhereIf(query.EntityType is not null, r => r.EntityType == query.EntityType)
            .WhereIf(query.EntityId is not null, r => r.EntityId == query.EntityId)
            .WhereIf(query.UserId is not null, r => r.UserId == query.UserId)
            .WhereIf(query.ScopeId is not null, r => r.ScopeId == query.ScopeId)
            .WhereIf(query.TraceId is not null, r => r.TraceId == query.TraceId)
            .WhereIf(query.Application is not null, r => r.Application == query.Application)
            .WhereIf(query.Channel is not null, r => r.Channel == query.Channel)
            .WhereIf(query.UnitId is not null, r => r.UnitId == query.UnitId)
            .WhereIf(query.ActingForUserId is not null, r => r.ActingForUserId == query.ActingForUserId)
            .WhereIf(query.SessionId is not null, r => r.SessionId == query.SessionId)
            .WhereIf(query.OccurredFrom is not null, r => r.OccurredAt >= query.OccurredFrom)
            .WhereIf(query.OccurredBefore is not null, r => r.OccurredAt < query.OccurredBefore)
            .WhereIf(query.Action is not null, r => r.Action == query.Action)
            .OrderByDescending(r => r.OccurredAt)
            .ThenByDescending(r => r.Sequence)
            .ToPagedResultAsync(query, r => r, cancellationToken).ConfigureAwait(false);

        return PagedResult.Create([.. page.Items.Select(ToItem)], query, page.TotalItems);
    }

    private static AuditRecordItem ToItem(AuditRecordRow row) => new()
    {
        RecordId = row.RecordId,
        ScopeId = row.ScopeId,
        ParentScopeId = row.ParentScopeId,
        ScopeKey = row.ScopeKey,
        ScopeParameters = Values(row.ScopeParameters),
        TraceId = row.TraceId,
        UserId = row.UserId,
        Application = row.Application,
        Channel = row.Channel,
        UnitId = row.UnitId,
        ActingForUserId = row.ActingForUserId,
        SessionId = row.SessionId,
        OccurredAt = row.OccurredAt,
        Module = row.Module,
        EntityType = row.EntityType,
        EntityId = row.EntityId,
        Action = row.Action,
        EventKey = row.EventKey,
        Changes = JsonSerializer.Deserialize<List<AuditWireFieldChange>>(row.Changes, JsonSerializerOptions.Web) ?? [],
        Extensions = row.Extensions is null ? [] : Values(row.Extensions),
    };

    private static Dictionary<string, AuditWireValue> Values(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, AuditWireValue>>(json, JsonSerializerOptions.Web) ?? [];
}
