using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace Moderato.AspNetCore.Bff;

/// <summary>What the provider or the directory says of a signed-in user now: on <c>HttpContext.Features</c> during the
/// request that asked again (<see cref="BffSessionSettings.RecheckInterval"/>), after the BFF validated the
/// session.</summary>
/// <param name="SignIn">The claims, as at a sign-in: the ID token's, or the Windows account with its
/// groups.</param>
public sealed record RecheckedSignIn(ClaimsPrincipal SignIn);

// Asks the provider or the directory again whether the user may still sign in, and with which roles.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class SignInRecheck(
    ProviderSessionStore store,
    OpenIdConnectRecheck openIdConnect,
    WindowsRecheck windows,
    TimeProvider time
)
{
    private const string CheckedAtItem = ".moderato.bff.provider-checked-at";

    public static void MarkChecked(AuthenticationProperties properties, DateTimeOffset at) =>
        SessionLifetime.Write(properties, CheckedAtItem, at);

    public async Task<RecheckResult> RunAsync(
        ClaimsPrincipal session,
        AuthenticationProperties properties,
        BffSessionSettings settings)
    {
        var now = time.GetUtcNow();
        if (SessionLifetime.Read(properties, CheckedAtItem) is not { } checkedAt
            || now - checkedAt < settings.RecheckInterval
            || KeptSessions.SessionIdOf(session) is not { } sessionId)
            return RecheckResult.NotNow;

        // Never the token of the request: a browser that goes away must not lose the refresh token just received.
        var ct = CancellationToken.None;
        var isWindows = session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value == BffDefaults.WindowsScheme;
        if (!isWindows && await openIdConnect.AdoptAsync(sessionId, checkedAt, ct) is { } known
            && now - known.CheckedAt < settings.RecheckInterval)
            return known;

        if (!await store.TryBeginCheckAsync(sessionId, ct))
            return RecheckResult.NotNow;

        var result = RecheckResult.NotNow;
        try
        {
            result = isWindows ? await windows.RunAsync(session) : await openIdConnect.RunAsync(sessionId);
        }
        finally
        {
            await store.EndCheckAsync(sessionId, isAnswered: result != RecheckResult.NotNow, ct);
        }

        return result;
    }
}

// NotNow: not due, somebody else is asking, or no answer: the session goes on as it is.
internal sealed record RecheckResult(
    bool IsEnded,
    DateTimeOffset CheckedAt,
    ClaimsPrincipal? SignIn
)
{
    public static readonly RecheckResult NotNow = new(IsEnded: false, default, SignIn: null);
    public static readonly RecheckResult Ended = new(IsEnded: true, default, SignIn: null);
}
