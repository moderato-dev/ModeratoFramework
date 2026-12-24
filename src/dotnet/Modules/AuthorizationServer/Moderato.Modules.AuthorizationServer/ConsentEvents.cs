using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer;

// Without an ISecurityEventRecorder (the identity module's) nothing is recorded.
internal static class ConsentEvents
{
    public static Task GivenAsync(
        IServiceProvider services,
        ConsentOwner owner,
        string clientId,
        IReadOnlyList<string> groups,
        CancellationToken ct) => RecordAsync(
            services,
            new SecurityEvent(SecurityEventKeys.ConsentGiven)
            {
                AccountUserId = owner.UserId,
                UserId = owner.UserId,
                TenantId = TenantId.TryParse(owner.TenantId, null, out var tenant) ? tenant.Value : null,
                Channel = WorkChannels.Web,
                Parameters = new Dictionary<string, AuditValue>
                {
                    ["application"] = clientId,
                    ["groups"] = string.Join(' ', groups),
                },
            },
            ct);

    public static Task WithdrawnAsync(
        IServiceProvider services,
        string userId,
        string clientId,
        CancellationToken ct) => RecordAsync(
            services,
            new SecurityEvent(SecurityEventKeys.ConsentWithdrawn)
            {
                AccountUserId = userId,
                UserId = services.GetService<ICurrentUser>()?.UserId,
                Parameters = new Dictionary<string, AuditValue> { ["application"] = clientId },
            },
            ct);

    private static Task RecordAsync(IServiceProvider services, SecurityEvent securityEvent, CancellationToken ct) =>
        services.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(securityEvent, ct)
            : Task.CompletedTask;
}
