using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity;

internal enum CodeAnswer
{
    Right,
    Wrong,
    TooMany,
}

// A new login with the address of an existing user: what the person must prove, and the sign-in after that.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class LoginLinks(
    AppUserSessions sessions,
    PendingLoginStore pending,
    TimeProvider time
)
{
    private const int CodeDigits = 8;
    private const int MaxCodes = 5;
    private const int MaxAttempts = 10;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    // Returns the page that asks.
    public async Task<string> AskAsync(
        HttpContext context,
        AuthenticationTicket session,
        ClaimsPrincipal signIn,
        UserLoginInfo login,
        string displayName,
        KnownEmail known)
    {
        var tenant = SessionTenants.TenantOf(context, session.Principal);
        var returnUrl = session.Properties.RedirectUri ?? "/";
        var question = new PendingLogin
        {
            Id = PendingLoginStore.NewId(),
            UserId = known.User!.Value.Value,
            TenantId = tenant?.ToString(),
            ReturnUrl = returnUrl,
            Link = new PendingLink
            {
                Scheme = session.AuthenticationScheme,
                LoginProvider = login.LoginProvider,
                ProviderKey = login.ProviderKey,
                ProviderName = login.ProviderDisplayName,
                DisplayName = displayName,
                Email = known.Email,
                Session = TicketSerializer.Default.Serialize(session),
                SignIn = TicketSerializer.Default.Serialize(
                    new AuthenticationTicket(signIn, session.AuthenticationScheme)),
                IsCodeNeeded = known.Linking.HasFlag(KnownEmailLinking.CodeByMail),
                IsOldSignInNeeded = known.Linking.HasFlag(KnownEmailLinking.OldSignIn),
            },
        };
        if (question.Link.IsCodeNeeded)
            question = await WithNewCodeAsync(question, context.RequestAborted) ?? question;

        await pending.StartAsync(context, question);
        return await SessionTenants.UrlInTenantAsync(
            context,
            tenant,
            SignInPage.PathOf(returnUrl, tenant));
    }

    // False: too many codes for this user.
    public async Task<bool> SendCodeAsync(PendingLogin question, CancellationToken ct)
    {
        if (await WithNewCodeAsync(question, ct) is not { } sent)
            return false;

        await pending.SaveAsync(sent, ct);
        return true;
    }

    public async Task<CodeAnswer> CheckCodeAsync(PendingLogin question, string code, CancellationToken ct)
    {
        if (!await pending.TryCountAsync("attempt", question.UserId, MaxAttempts, ct))
            return CodeAnswer.TooMany;

        return question.Link!.Code is { } sent
            && time.GetUtcNow() < question.Link.CodeExpiresAt
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(code))
                ? CodeAnswer.Right
                : CodeAnswer.Wrong;
    }

    // Every proof is there: the login is the user's, and the sign-in goes on as with a known login. Returns the page.
    public async Task<string> FinishAsync(HttpContext context, PendingLogin question)
    {
        var ct = context.RequestAborted;
        await pending.RemoveAsync(context, question.Id);
        var link = question.Link!;
        var user = AppUserId.From(question.UserId);
        var session = TicketSerializer.Default.Deserialize(link.Session)!;
        var signIn = TicketSerializer.Default.Deserialize(link.SignIn)!.Principal;
        var isLinked = await sessions.InTenantAsync(question.Tenant, user, sessionId: null, async services =>
        {
            var store = services.GetRequiredService<IAppUserStore>();
            return await store.FindByIdAsync(user, ct) is { IsEnabled: true }
                && await store.AddLoginAsync(user, link.Login, ct);
        }, ct);
        var signedIn = isLinked
            ? (await sessions.SignInAsync(
                session.Principal,
                link.Scheme,
                link.Login,
                link.DisplayName,
                signIn,
                fixedRoles: null,
                ct)).Session
            : null;
        if (signedIn is null)
        {
            return await SessionTenants.UrlInTenantAsync(
                context,
                question.Tenant,
                InvitationClaim.Of(signIn) is null ? BffDefaults.SignInRefusedPath : InvitationSignIn.RefusedPath);
        }

        AppUserSignIn.Mark(session.Properties);
        session.Properties.RedirectUri = null;
        return await TenantSignIn.SignInAsync(
            context,
            signedIn,
            SessionTenants.RequestedIn(session.Properties),
            question.ReturnUrl,
            session.Properties);
    }

    private async Task<PendingLogin?> WithNewCodeAsync(PendingLogin question, CancellationToken ct)
    {
        if (!await pending.TryCountAsync("code", question.UserId, MaxCodes, ct))
            return null;

        var limit = (int)Math.Pow(10, CodeDigits);
        var code = RandomNumberGenerator.GetInt32(limit).ToString($"D{CodeDigits}", CultureInfo.InvariantCulture);
        var user = AppUserId.From(question.UserId);
        await sessions.InTenantAsync(question.Tenant, user: null, sessionId: null, async services =>
        {
            await services.GetRequiredService<ILoginCodeMail>().SendAsync(user, code, ct);
            return true;
        }, ct);
        return question with
        {
            Link = question.Link! with { Code = code, CodeExpiresAt = time.GetUtcNow() + CodeLifetime },
        };
    }
}
