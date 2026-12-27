using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Bff;

// What a session remembers of the sign-in at the provider it came from. Absent in the sessions of other schemes and in
// those from before this existed.
internal static class ProviderSessions
{
    private const string SessionItem = ".moderato.bff.provider-session";
    private const string UserItem = ".moderato.bff.provider-user";

    // Only until the session starts: never in the ticket.
    private const string RefreshTokenItem = ".moderato.bff.refresh-token";

    public static string SessionOf(string issuer, string sid) => $"{issuer}|{sid}";

    public static string UserOf(ClaimsPrincipal idToken) =>
        UserOf(idToken.FindFirst("iss")?.Value ?? "", idToken.FindFirst(BffClaims.Subject)?.Value ?? "");

    public static string UserOf(string issuer, string subject) => $"{issuer}|{subject}";

    public static void Remember(AuthenticationProperties properties, ClaimsPrincipal idToken, string? refreshToken)
    {
        properties.Items[UserItem] = UserOf(idToken);
        if (idToken.FindFirst("sid")?.Value is { Length: > 0 } sid)
            properties.Items[SessionItem] = SessionOf(idToken.FindFirst("iss")?.Value ?? "", sid);
        if (!string.IsNullOrEmpty(refreshToken))
            properties.Items[RefreshTokenItem] = refreshToken;
    }

    public static async Task StartAsync(
        HttpContext context,
        ClaimsPrincipal session,
        AuthenticationProperties properties,
        DateTimeOffset now)
    {
        properties.Items.Remove(RefreshTokenItem, out var refreshToken);
        if (KeptSessions.SessionIdOf(session) is not { } sessionId)
            return;

        var store = context.RequestServices.GetRequiredService<ProviderSessionStore>();
        var expiresAt = SessionLifetime.Read(properties, BffTicketStore.AbsoluteExpiryItem) ?? now;
        if (properties.Items.TryGetValue(SessionItem, out var providerSession) && providerSession is not null)
            await store.AddSessionAsync(providerSession, sessionId, context.RequestAborted);

        if (properties.Items.TryGetValue(UserItem, out var user) && user is not null)
        {
            await store.KeepTokensAsync(
                sessionId,
                new ProviderTokens(refreshToken, user, now, expiresAt) { Session = providerSession },
                context.RequestAborted);
            if (refreshToken is not null)
                SignInRecheck.MarkChecked(properties, now);
        }
        else if (session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value == BffDefaults.WindowsScheme
            && context.RequestServices.GetService<IWindowsDirectory>() is not null)
        {
            SignInRecheck.MarkChecked(properties, now);
        }
    }

    public static async Task<bool> IsEndedAsync(HttpContext context, AuthenticationProperties properties)
    {
        var store = context.RequestServices.GetRequiredService<ProviderSessionStore>();
        var isOpen = properties.Items.TryGetValue(SessionItem, out var session) && session is not null
            ? store.IsOpenAsync(session, context.RequestAborted)
            : Task.FromResult(true);
        var isUserEnded = properties.Items.TryGetValue(UserItem, out var user) && user is not null
            ? store.IsUserEndedSinceAsync(user, SessionLifetime.SignedInAt(properties), context.RequestAborted)
            : Task.FromResult(false);
        await Task.WhenAll(isOpen, isUserEnded);
        return !await isOpen || await isUserEnded;
    }
}
