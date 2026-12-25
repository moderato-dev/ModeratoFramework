using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Bff;

// The session of the ticket in the app's IUserSessions, when it has one.
internal static class KeptSessions
{
    // Absent: the user is not kept there, or the session is from before the app had one.
    private const string KeptItem = ".moderato.bff.kept";
    private const int MaxUserAgentLength = 512;

    public static async Task StartAsync(
        HttpContext context,
        ClaimsPrincipal session,
        AuthenticationProperties properties,
        DateTimeOffset expiresAt)
    {
        if (context.RequestServices.GetService<IUserSessions>() is not { } sessions
            || SessionIdOf(session) is not { } sessionId
            || session.FindFirst(BffClaims.Subject)?.Value is not { } userId)
            return;

        var userAgent = context.Request.Headers.UserAgent.ToString();
        var address = context.Connection.RemoteIpAddress;
        var isKept = await sessions.StartAsync(
            new NewUserSession(
                sessionId,
                userId,
                session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value ?? BffDefaults.OpenIdConnectScheme,
                expiresAt)
            {
                TenantId = SessionTenants.IsMultiTenant(context) ? SessionTenants.TenantOf(context, session) : null,
                UserAgent = userAgent.Length == 0
                    ? null
                    : userAgent[..Math.Min(userAgent.Length, MaxUserAgentLength)],
                IpAddress = (address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address)?.ToString(),
            },
            context.RequestAborted);
        if (isKept)
            properties.Items[KeptItem] = "1";
    }

    public static async Task<bool> IsEndedAsync(
        HttpContext context,
        ClaimsPrincipal session,
        AuthenticationProperties properties,
        DateTimeOffset expiresAt) =>
        properties.Items.ContainsKey(KeptItem)
        && context.RequestServices.GetService<IUserSessions>() is { } sessions
        && !await sessions.ContinueAsync(SessionIdOf(session) ?? "", expiresAt, context.RequestAborted);

    public static Task EndAsync(HttpContext context, IReadOnlyCollection<string> sessionIds) =>
        sessionIds.Count > 0 && context.RequestServices.GetService<IUserSessions>() is { } sessions
            ? sessions.EndAsync(sessionIds, context.RequestAborted)
            : Task.CompletedTask;

    public static string? SessionIdOf(ClaimsPrincipal session) =>
        session.FindFirst(BffDefaults.SessionIdClaimType)?.Value;
}
