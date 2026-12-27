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
    public const string OtherTenant = "other-tenant";
    public const string TenantSuspended = "tenant-suspended";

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

    public static Task SignedOutAsync(
        HttpContext context,
        ClaimsPrincipal session,
        TenantId? tenant,
        bool isEverywhere)
    {
        var userId = session.FindFirst(BffClaims.Subject)?.Value;
        return RecordAsync(
            context,
            new SecurityEvent(isEverywhere ? SecurityEventKeys.SignedOutEverywhere : SecurityEventKeys.SignedOut)
            {
                AccountUserId = userId,
                UserId = userId,
                TenantId = tenant?.Value,
                SessionId = session.FindFirst(BffDefaults.SessionIdClaimType)?.Value,
                Channel = WorkChannels.Web,
                Parameters = new Dictionary<string, AuditValue>
                {
                    ["scheme"] = session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value ?? "",
                },
            });
    }

    // Refused for its tenant: another one than the user's, or a suspended one.
    public static Task TenantRefusedAsync(
        HttpContext context,
        string scheme,
        string reason,
        TenantId? tenant,
        string? userId) =>
        RecordAsync(context, new SecurityEvent(SecurityEventKeys.SignInFailed)
        {
            AccountUserId = userId,
            TenantId = tenant?.Value,
            Channel = WorkChannels.Web,
            Parameters = new Dictionary<string, AuditValue> { ["scheme"] = scheme, ["reason"] = reason },
        });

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

    public static Task PasswordChangedAsync(HttpContext context, string userId) =>
        RecordAsync(context, new SecurityEvent(SecurityEventKeys.PasswordChanged)
        {
            AccountUserId = userId,
            UserId = userId,
            Channel = WorkChannels.Web,
        });

    public static Task SessionsEndedAsync(HttpContext context, int count)
    {
        var userId = context.User.FindFirst(BffClaims.Subject)?.Value;
        return RecordAsync(context, new SecurityEvent(SecurityEventKeys.SessionsEnded)
        {
            AccountUserId = userId,
            UserId = userId,
            TenantId = SessionTenants.TenantOf(context, context.User)?.Value,
            SessionId = KeptSessions.SessionIdOf(context.User),
            Channel = WorkChannels.Web,
            Parameters = new Dictionary<string, AuditValue> { ["count"] = count },
        });
    }

    private static Task RecordAsync(HttpContext context, SecurityEvent securityEvent) =>
        context.RequestServices.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(securityEvent, context.RequestAborted)
            : Task.CompletedTask;
}
