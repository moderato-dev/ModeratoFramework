using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// Without an ISecurityEventRecorder (the identity module's) nothing is recorded.
internal static class BffSecurityEvents
{
    public static Task SignedInAsync(HttpContext context, ClaimsPrincipal session, string tenantClaimType)
    {
        var userId = session.FindFirst(BffClaims.Subject)?.Value;
        return RecordAsync(context, new SecurityEvent(SecurityEventKeys.SignedIn)
        {
            AccountUserId = userId,
            UserId = userId,
            TenantId = TenantId.TryParse(session.FindFirst(tenantClaimType)?.Value, null, out var tenant)
                ? tenant.Value
                : null,
            SessionId = session.FindFirst(BffDefaults.SessionIdClaimType)?.Value,
            Channel = WorkChannels.Web,
            Parameters = new Dictionary<string, AuditValue>
            {
                ["scheme"] = session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value ?? "",
            },
        });
    }

    // Never the typed user name: people type passwords there.
    public static Task LocalSignInFailedAsync(HttpContext context, LocalSignInOutcome outcome) =>
        RecordAsync(context, new SecurityEvent(SecurityEventKeys.SignInFailed)
        {
            AccountUserId = outcome.UserId,
            Channel = WorkChannels.Web,
            Parameters = new Dictionary<string, AuditValue>
            {
                ["scheme"] = BffDefaults.LocalScheme,
                ["reason"] = outcome.FailureReason ?? "unknown",
            },
        });

    private static Task RecordAsync(HttpContext context, SecurityEvent securityEvent) =>
        context.RequestServices.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(securityEvent, context.RequestAborted)
            : Task.CompletedTask;
}
