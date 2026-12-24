using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Domain;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Audit.Infrastructure;

internal sealed class AuditRecordReadStore(
    AuditDbContext db,
    ITenantContext? tenantContext
) : IAuditRecordReadStore
{
    public Task<PagedResult<AuditRecordItem>> SearchAsync(
        AuditRecordsQuery query,
        AuditRights rights,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext?.TenantId?.Value;
        return PageAsync(
            db.Records.Where(r => r.TenantId == tenantId).Where(r =>
                ((r.Category == AuditRecordConstants.ChangeCategory
                        || r.Category == AuditRecordConstants.CustomCategory)
                    && rights.ChangesOf.Contains(r.Module))
                || (r.Category == AuditRecordConstants.ReadCategory && rights.ReadsOf.Contains(r.Module))
                || (r.Category == AuditRecordConstants.SecurityCategory && rights.CanReadSecurity)),
            query,
            cancellationToken);
    }

    public Task<PagedResult<AuditRecordItem>> SearchPlatformSecurityAsync(
        AuditRecordsQuery query,
        CancellationToken cancellationToken) =>
        PageAsync(
            db.Records.Where(r => r.Category == AuditRecordConstants.SecurityCategory),
            query,
            cancellationToken);

    // Own = about the user's account, whoever did it; what the user did to another account is that account's event.
    public Task<PagedResult<AuditRecordItem>> SearchOwnSecurityAsync(
        AuditRecordsQuery query,
        string userId,
        CancellationToken cancellationToken) =>
        PageAsync(
            db.Records.Where(r => r.Category == AuditRecordConstants.SecurityCategory
                && r.EntityType == AuditRecordConstants.UserEntityType
                && r.EntityId == userId),
            query,
            cancellationToken);

    private static async Task<PagedResult<AuditRecordItem>> PageAsync(
        IQueryable<AuditRecordRow> records,
        AuditRecordsQuery query,
        CancellationToken cancellationToken)
    {
        var page = await records.AsNoTracking()
            .WhereIf(query.Module is not null, r => r.Module == query.Module)
            .WhereIf(query.EntityType is not null, r => r.EntityType == query.EntityType)
            .WhereIf(query.EntityId is not null, r => r.EntityId == query.EntityId)
            .WhereIf(query.UserId is not null, r => r.UserId == query.UserId)
            .WhereIf(query.SystemActor is not null, r => r.SystemActor == query.SystemActor)
            .WhereIf(query.TriggeredByUserId is not null, r => r.TriggeredByUserId == query.TriggeredByUserId)
            .WhereIf(query.ScopeId is not null, r => r.ScopeId == query.ScopeId)
            .WhereIf(query.TraceId is not null, r => r.TraceId == query.TraceId)
            .WhereIf(query.Application is not null, r => r.Application == query.Application)
            .WhereIf(query.Channel is not null, r => r.Channel == query.Channel)
            .WhereIf(query.UnitId is not null, r => r.UnitId == query.UnitId)
            .WhereIf(query.ActingForUserId is not null, r => r.ActingForUserId == query.ActingForUserId)
            .WhereIf(query.SessionId is not null, r => r.SessionId == query.SessionId)
            .WhereIf(query.OccurredFrom is not null, r => r.OccurredAt >= query.OccurredFrom)
            .WhereIf(query.OccurredBefore is not null, r => r.OccurredAt < query.OccurredBefore)
            .WhereIf(query.Category is not null, r => r.Category == query.Category)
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
        Category = row.Category,
        ScopeParameters = Values(row.ScopeParameters),
        TraceId = row.TraceId,
        UserId = row.UserId,
        SystemActor = row.SystemActor,
        TriggeredByUserId = row.TriggeredByUserId,
        TenantId = row.TenantId,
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
