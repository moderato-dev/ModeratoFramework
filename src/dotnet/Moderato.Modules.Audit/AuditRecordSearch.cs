using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Modules.Audit.Contracts;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit;

/// <summary>
/// Searches the stored records of the scope's tenant (host scope: the records without a tenant), newest first: <c>OccurredAt</c>
/// descending, then store order descending, so equal times keep one order across pages.
/// </summary>
internal sealed class AuditRecordSearch(AuditDbContext db, ITenantContext? tenantContext)
{
    public async Task<PagedResult<AuditRecordItem>> SearchAsync(AuditRecordsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var tenantId = tenantContext?.TenantId?.Value;
        var records = db.Records.AsNoTracking().Where(r => r.TenantId == tenantId);
        if (query.Module is { } module) records = records.Where(r => r.Module == module);
        if (query.EntityType is { } entityType) records = records.Where(r => r.EntityType == entityType);
        if (query.EntityId is { } entityId) records = records.Where(r => r.EntityId == entityId);
        if (query.UserId is { } userId) records = records.Where(r => r.UserId == userId);
        if (query.ScopeId is { } scopeId) records = records.Where(r => r.ScopeId == scopeId);
        if (query.TraceId is { } traceId) records = records.Where(r => r.TraceId == traceId);
        if (query.OccurredFrom is { } from) records = records.Where(r => r.OccurredAt >= from);
        if (query.OccurredBefore is { } before) records = records.Where(r => r.OccurredAt < before);
        if (query.Action is { } action) records = records.Where(r => r.Action == action);

        var total = await records.LongCountAsync(cancellationToken).ConfigureAwait(false);
        var skip = (long)(query.Page - 1) * query.PageSize;
        var rows = skip >= total
            ? []
            : await records
                .OrderByDescending(r => r.OccurredAt)
                .ThenByDescending(r => r.Sequence)
                .Skip((int)skip)
                .Take(query.PageSize)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

        return PagedResult.Create([.. rows.Select(ToItem)], query, total);
    }

    private static AuditRecordItem ToItem(AuditRecordRow row) => new()
    {
        RecordId = row.RecordId,
        ScopeId = row.ScopeId,
        ParentScopeId = row.ParentScopeId,
        ScopeKey = row.ScopeKey,
        ScopeParameters = JsonSerializer.Deserialize<Dictionary<string, AuditWireValue>>(row.ScopeParameters, JsonSerializerOptions.Web) ?? [],
        TraceId = row.TraceId,
        UserId = row.UserId,
        OccurredAt = row.OccurredAt,
        Module = row.Module,
        EntityType = row.EntityType,
        EntityId = row.EntityId,
        Action = row.Action,
        EventKey = row.EventKey,
        Changes = JsonSerializer.Deserialize<List<AuditWireFieldChange>>(row.Changes, JsonSerializerOptions.Web) ?? [],
    };
}
