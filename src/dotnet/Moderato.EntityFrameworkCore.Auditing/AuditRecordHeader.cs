using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.EntityFrameworkCore.Auditing;

// What every record of one save shares: scope, who, where from, tenant and time.
internal sealed record AuditRecordHeader(
    AuditScopeId ScopeId,
    AuditScopeId? ParentScopeId,
    string ScopeKey,
    AuditCategory Category,
    IReadOnlyDictionary<string, AuditValue> ScopeParameters,
    IReadOnlyDictionary<string, AuditValue> Extensions,
    string? TraceId,
    ICurrentUser? User,
    WorkOrigin Origin,
    Guid? TenantId,
    DateTimeOffset OccurredAt
)
{
    public static AuditRecordHeader Of(IServiceProvider scope, DateTimeOffset now, ICurrentUser? user)
    {
        var current = scope.GetRequiredService<IAuditContext>().Current;
        var origin = scope.GetService<ICurrentOrigin>()?.Origin ?? WorkOrigin.None;
        return new AuditRecordHeader(
            current?.Id ?? new AuditScopeId(Guid.CreateVersion7(now)),
            current?.ParentId,
            current?.Key ?? EntityFrameworkAuditing.UnscopedKey,
            current?.Category ?? AuditCategory.Change,
            current?.Parameters ?? new Dictionary<string, AuditValue>(),
            current?.Extensions ?? new Dictionary<string, AuditValue>(),
            current?.TraceId ?? Activity.Current?.TraceId.ToHexString(),
            user,
            // System work has no caller: the app itself did it.
            origin with
            {
                Application = origin.Application ?? scope.GetService<IHostEnvironment>()?.ApplicationName
            },
            scope.GetService<ITenantContext>()?.TenantId?.Value,
            now);
    }

    public AuditRecord ToRecord(
        Guid recordId,
        string module,
        string? entityType,
        string? entityId,
        AuditAction action) => new()
        {
            Id = recordId,
            ScopeId = ScopeId,
            ParentScopeId = ParentScopeId,
            ScopeKey = ScopeKey,
            Category = Category,
            ScopeParameters = ScopeParameters,
            Extensions = Extensions,
            TraceId = TraceId,
            UserId = User?.UserId,
            SystemActor = User?.SystemActor,
            TriggeredByUserId = User?.TriggeredByUserId,
            Application = Origin.Application,
            Channel = Origin.Channel,
            UnitId = Origin.UnitId,
            ActingForUserId = Origin.ActingForUserId,
            SessionId = Origin.SessionId,
            TenantId = TenantId,
            OccurredAt = OccurredAt,
            ModuleName = module,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
        };
}
