using System.Linq.Expressions;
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
    private const int MaxTreeDepth = 50;
    private const int MaxTreeScopes = 200;
    private const int MaxTreeRecords = 500;

    public Task<PagedResult<AuditRecordItem>> SearchAsync(
        AuditRecordsQuery query,
        AuditRights rights,
        CancellationToken cancellationToken) =>
        PageAsync(OfTenant().Where(IsVisible(rights)), query, cancellationToken);

    public async Task<AuditScopeTree> GetScopeTreeAsync(
        Guid scopeId,
        AuditRights rights,
        CancellationToken cancellationToken)
    {
        var root = await FindRootAsync(scopeId, cancellationToken).ConfigureAwait(false);
        var (scopes, hasMoreScopes) = await FindScopesBelowAsync(root, cancellationToken).ConfigureAwait(false);
        var rows = await OfTenant()
            .AsNoTracking()
            .Where(IsVisible(rights))
            .Where(r => scopes.Contains(r.ScopeId))
            .OrderBy(r => r.OccurredAt)
            .ThenBy(r => r.Sequence)
            .Take(MaxTreeRecords + 1)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return new AuditScopeTree
        {
            RootScopeId = root,
            Records = [.. rows.Take(MaxTreeRecords).Select(ToItem)],
            IsTruncated = hasMoreScopes || rows.Count > MaxTreeRecords,
        };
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

    private static Expression<Func<AuditRecordRow, bool>> IsVisible(AuditRights rights) => r =>
        ((r.Category == AuditRecordConstants.ChangeCategory || r.Category == AuditRecordConstants.CustomCategory)
            && rights.ChangesOf.Contains(r.Module))
        || (r.Category == AuditRecordConstants.ReadCategory && rights.ReadsOf.Contains(r.Module))
        || (r.Category == AuditRecordConstants.SecurityCategory && rights.CanReadSecurity);

    private IQueryable<AuditRecordRow> OfTenant()
    {
        var tenantId = tenantContext?.TenantId?.Value;
        return db.Records.Where(r => r.TenantId == tenantId);
    }

    // Both walks ignore the caller's rights: a scope the caller may not see still links the ones above and below it.
    private async Task<Guid> FindRootAsync(Guid scopeId, CancellationToken cancellationToken)
    {
        var path = new HashSet<Guid> { scopeId };
        var root = scopeId;
        while (path.Count < MaxTreeDepth)
        {
            var current = root;
            var parent = await OfTenant()
                .Where(r => r.ScopeId == current && r.ParentScopeId != null)
                .Select(r => r.ParentScopeId)
                .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (parent is not { } parentId || !path.Add(parentId))
                break;

            root = parentId;
        }

        return root;
    }

    private async Task<(IReadOnlyCollection<Guid> Scopes, bool HasMore)> FindScopesBelowAsync(
        Guid root,
        CancellationToken cancellationToken)
    {
        var scopes = new HashSet<Guid> { root };
        IReadOnlyList<Guid> level = [root];
        while (level.Count > 0)
        {
            var parents = level;
            var children = await OfTenant()
                .Where(r => r.ParentScopeId != null && parents.Contains(r.ParentScopeId.Value))
                .Select(r => r.ScopeId)
                .Distinct()
                .Take(MaxTreeScopes + 1)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            level = [.. children.Where(scopes.Add)];
            if (scopes.Count > MaxTreeScopes)
                return ([.. scopes.Take(MaxTreeScopes)], true);
        }

        return (scopes, false);
    }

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
