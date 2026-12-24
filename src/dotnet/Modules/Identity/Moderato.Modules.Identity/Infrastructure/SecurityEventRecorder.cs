using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.Modules.Identity.Infrastructure;

// In a scope of its own: the user, tenant and session of the event are not those of the request (a sign-in has none
// yet), and the event stays when the request fails. The record names the tenant, the message does not: messages of a
// suspended tenant wait, and its refused sign-ins and suspension must be visible now.
internal sealed class SecurityEventRecorder(
    IServiceScopeFactory scopes,
    ICurrentOrigin caller,
    TimeProvider time,
    IHostEnvironment? host = null
) : ISecurityEventRecorder
{
    public const string UserEntityType = "user";

    public async Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(securityEvent);

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        using var action = services.GetRequiredService<IAuditScopeFactory>().Begin(
            securityEvent.Key,
            securityEvent.Parameters,
            AuditCategory.Security);
        services.GetRequiredKeyedService<IAuditRecordSink>(IdentityModuleTables.Schema).Add(
            ToRecord(securityEvent, action));
        await services.GetRequiredService<IdentityModuleDbContext>().SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private AuditRecord ToRecord(SecurityEvent securityEvent, IAuditScope action)
    {
        var now = time.GetUtcNow();
        var origin = caller.Origin;
        return new AuditRecord
        {
            Id = Guid.CreateVersion7(now),
            ScopeId = action.Id,
            ParentScopeId = action.ParentId,
            ScopeKey = action.Key,
            Category = action.Category,
            ScopeParameters = action.Parameters,
            Extensions = action.Extensions,
            TraceId = action.TraceId,
            UserId = securityEvent.UserId,
            TenantId = securityEvent.TenantId,
            Application = origin.Application ?? host?.ApplicationName,
            Channel = securityEvent.Channel ?? origin.Channel,
            UnitId = origin.UnitId,
            ActingForUserId = origin.ActingForUserId,
            SessionId = securityEvent.SessionId ?? origin.SessionId,
            OccurredAt = now,
            ModuleName = IdentityModuleTables.Schema,
            EntityType = securityEvent.AccountUserId is null ? null : UserEntityType,
            EntityId = securityEvent.AccountUserId,
            Action = AuditAction.Recorded,
        };
    }
}
