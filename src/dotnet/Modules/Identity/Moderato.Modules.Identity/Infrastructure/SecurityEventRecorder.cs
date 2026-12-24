using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Identity.Infrastructure;

// In a scope of its own: the user, tenant and session of the event are not those of the request (a sign-in has none
// yet), and the event stays when the request fails.
internal sealed class SecurityEventRecorder(
    IServiceScopeFactory scopes,
    ICurrentOrigin caller
) : ISecurityEventRecorder
{
    public const string UserEntityType = "user";

    public async Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(securityEvent);

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (securityEvent.UserId is { } userId)
            services.GetRequiredService<CurrentUserAccessor>().Set(userId);
        if (securityEvent.TenantId is { } tenantId)
            services.GetService<TenantContextAccessor>()?.Set(TenantId.From(tenantId));
        services.GetRequiredService<CurrentOriginAccessor>().Set(caller.Origin with
        {
            Channel = securityEvent.Channel ?? caller.Origin.Channel,
            SessionId = securityEvent.SessionId ?? caller.Origin.SessionId,
        });

        var audit = services.GetRequiredKeyedService<IAuditRecorder>(IdentityModuleTables.Schema);
        audit.Record(
            securityEvent.Key,
            securityEvent.Parameters,
            AuditCategory.Security,
            securityEvent.AccountUserId is { } account ? new AuditSubject(UserEntityType, account) : null);
        await services.GetRequiredService<IdentityModuleDbContext>().SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
