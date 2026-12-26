using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

// Without an ISecurityEventRecorder (the identity module's) nothing is recorded.
internal static class IdentitySecurityEvents
{
    public static Task SignInFailedAsync(
        IServiceProvider services,
        string scheme,
        string reason,
        TenantId? tenant,
        AppUserId? user,
        CancellationToken ct) =>
        services.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(
                new SecurityEvent(SecurityEventKeys.SignInFailed)
                {
                    AccountUserId = user?.ToString(),
                    TenantId = tenant?.Value,
                    Channel = WorkChannels.Web,
                    Parameters = new Dictionary<string, AuditValue> { ["scheme"] = scheme, ["reason"] = reason },
                },
                ct)
            : Task.CompletedTask;
}
