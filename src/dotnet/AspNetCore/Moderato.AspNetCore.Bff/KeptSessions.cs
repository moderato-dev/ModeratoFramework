using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Bff;

// The session of the ticket in the IUserSessions that keeps it. The last registered one is asked first: a module that
// knows its users goes before the session store, which keeps everybody.
internal static class KeptSessions
{
    // The type that keeps it, or "1" of an older version: the default one. Absent: nothing keeps it.
    private const string KeptItem = ".moderato.bff.kept";
    private const int MaxUserAgentLength = 512;

    public static async Task StartAsync(
        HttpContext context,
        ClaimsPrincipal session,
        AuthenticationProperties properties,
        DateTimeOffset expiresAt)
    {
        if (SessionIdOf(session) is not { } sessionId
            || session.FindFirst(BffClaims.Subject)?.Value is not { } userId)
            return;

        var userAgent = context.Request.Headers.UserAgent.ToString();
        var address = context.Connection.RemoteIpAddress;
        var started = new NewUserSession(
            sessionId,
            userId,
            session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value ?? BffDefaults.OpenIdConnectScheme,
            expiresAt)
        {
            TenantId = SessionTenants.IsMultiTenant(context) ? SessionTenants.TenantOf(context, session) : null,
            UserAgent = userAgent.Length == 0 ? null : userAgent[..Math.Min(userAgent.Length, MaxUserAgentLength)],
            IpAddress = (address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address)?.ToString(),
        };
        foreach (var sessions in Enumerable.Reverse(Keepers(context)))
        {
            if (!await sessions.StartAsync(started, context.RequestAborted))
                continue;

            properties.Items[KeptItem] = NameOf(sessions);
            return;
        }
    }

    public static async Task<bool> IsEndedAsync(
        HttpContext context,
        ClaimsPrincipal session,
        AuthenticationProperties properties,
        DateTimeOffset expiresAt)
    {
        if (!properties.Items.TryGetValue(KeptItem, out var name))
            return false;

        var keepers = Keepers(context);
        var sessions = Array.Find(keepers, keeper => NameOf(keeper) == name) ?? keepers.LastOrDefault();
        return sessions is not null
            && !await sessions.ContinueAsync(SessionIdOf(session) ?? "", expiresAt, context.RequestAborted);
    }

    // Also what the BFF keeps of these sessions at the provider.
    public static async Task EndAsync(HttpContext context, IReadOnlyCollection<string> sessionIds)
    {
        if (sessionIds.Count == 0)
            return;

        await context.RequestServices.GetRequiredService<ProviderSessionStore>().ForgetAsync(
            sessionIds,
            context.RequestAborted);
        foreach (var sessions in Keepers(context))
            await sessions.EndAsync(sessionIds, context.RequestAborted);
    }

    // The last sign-in first.
    public static async Task<IReadOnlyList<UserSession>> ListAsync(HttpContext context, string userId)
    {
        var all = new List<UserSession>();
        foreach (var sessions in Keepers(context))
            all.AddRange(await sessions.ListAsync(userId, context.RequestAborted));
        return [.. all.OrderByDescending(session => session.SignedInAt)];
    }

    public static string? SessionIdOf(ClaimsPrincipal session) =>
        session.FindFirst(BffDefaults.SessionIdClaimType)?.Value;

    private static IUserSessions[] Keepers(HttpContext context) =>
        [.. context.RequestServices.GetServices<IUserSessions>()];

    private static string NameOf(IUserSessions sessions) => sessions.GetType().FullName!;
}
