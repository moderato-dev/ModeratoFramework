using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Audit.Contracts;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit;

/// <summary>
/// Searches the stored records of the scope's tenant (host scope: the records without a tenant), newest first:
/// <c>OccurredAt</c>
/// descending, then store order descending, so equal times keep one order across pages.
/// </summary>
internal sealed class AuditRecordSearch(
    AuditDbContext db,
    ITenantContext? tenantContext
)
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
        ScopeParameters = JsonSerializer.Deserialize<Dictionary<string, AuditWireValue>>(
            row.ScopeParameters,
            JsonSerializerOptions.Web) ?? [],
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
