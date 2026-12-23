using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

/// <summary>A local account whose password was right: what the session takes from it.</summary>
internal sealed record LocalAccount(
    string Id,
    string Name,
    string? Email,
    IReadOnlyList<string> Roles
);

/// <summary>
/// The outcome of a local sign-in: the account, or why not (a log reason without user name or password).
/// </summary>
internal sealed record LocalSignInOutcome(LocalAccount? Account, string? FailureReason);

/// <summary>
/// Checks a local account's password: the non-generic face of <see cref="LocalSignIn{TUser}"/> for the BFF endpoints.
/// </summary>
internal abstract class LocalSignIn
{
    /// <summary>The user name as Identity looks it up (Identity's <c>ILookupNormalizer</c>).</summary>
    public abstract string NormalizeUserName(string userName);

    public abstract Task<LocalSignInOutcome> CheckPasswordAsync(string userName, string password);
}

/// <summary>
/// ASP.NET Core Identity's own check: <see cref="SignInManager{TUser}.CheckPasswordSignInAsync"/> with lockout on
/// failure (Identity's lockout and sign-in options apply), then the account's claims through Identity's
/// <c>IUserClaimsPrincipalFactory</c>. Signs in nothing itself: the BFF endpoint signs the session cookie.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class LocalSignIn<TUser>(
    SignInManager<TUser> signIn
) : LocalSignIn
    where TUser : class
{
    private static string? _unknownUserHash;

    public override string NormalizeUserName(string userName) => signIn.UserManager.NormalizeName(userName) ?? "";

    public override async Task<LocalSignInOutcome> CheckPasswordAsync(string userName, string password)
    {
        if (userName.Length == 0 || password.Length == 0)
            return new LocalSignInOutcome(null, "empty");

        if (await signIn.UserManager.FindByNameAsync(userName) is not { } user)
        {
            // Hash anyway: an unknown user must cost the same time as a wrong password (no account enumeration by
            // timing).
            var hasher = signIn.UserManager.PasswordHasher;
            var stranger = (TUser)RuntimeHelpers.GetUninitializedObject(typeof(TUser));
            _ = hasher.VerifyHashedPassword(
                stranger,
                _unknownUserHash ??= hasher.HashPassword(stranger, Guid.NewGuid().ToString("N")),
                password);
            return new LocalSignInOutcome(null, "unknown-user");
        }

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
            return new LocalSignInOutcome(null, result.IsLockedOut
                ? "locked-out"
                : result.IsNotAllowed ? "not-allowed" : "wrong-password");

        // Two-factor is Identity's second step (TwoFactorSignInAsync), which this form does not have: refuse rather
        // than skip it.
        if (signIn.UserManager.SupportsUserTwoFactor && await signIn.UserManager.GetTwoFactorEnabledAsync(user))
            return new LocalSignInOutcome(null, "two-factor-unsupported");

        var principal = await signIn.CreateUserPrincipalAsync(user);
        var claimTypes = signIn.Options.ClaimsIdentity;
        var id = await signIn.UserManager.GetUserIdAsync(user);
        return new LocalSignInOutcome(new LocalAccount(
            id,
            await signIn.UserManager.GetUserNameAsync(user) ?? id,
            principal.FindFirst(claimTypes.EmailClaimType)?.Value,
            [.. principal.FindAll(claimTypes.RoleClaimType).Select(claim => claim.Value)]), null);
    }
}

/// <summary>
/// The <c>local</c> authentication scheme: authenticates nothing (the session cookie does), its challenge redirects to
/// the BFF's sign-in form with the return path.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the authentication system.")]
internal sealed class LocalSignInHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Redirect(
            $"{Request.PathBase}{BffDefaults.LocalSignInPath}"
            + $"?returnUrl={Uri.EscapeDataString(properties.RedirectUri ?? "/")}");
        return Task.CompletedTask;
    }
}

/// <summary>
/// The BFF's minimal sign-in form: user name, password, antiforgery token; no script, no style sheet, never framed.
/// </summary>
internal static class LocalSignInForm
{
    public const string UserNameField = "userName";
    public const string PasswordField = "password";
    public const string ReturnUrlField = "returnUrl";
    public const string FailedError = "sign-in-failed";

    public static string Render(string action, string tokenField, string token, string returnUrl, bool hasFailed)
    {
        var html = HtmlEncoder.Default;
        var error = hasFailed
            ? """<p role="alert">The user name or password is not right, or the account is locked for a while.</p>"""
            : "";
        return $"""
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Sign in</title></head>
            <body>
            <main>
            <h1>Sign in</h1>
            {error}
            <form method="post" action="{html.Encode(action)}">
            <input type="hidden" name="{html.Encode(tokenField)}" value="{html.Encode(token)}">
            <input type="hidden" name="{ReturnUrlField}" value="{html.Encode(returnUrl)}">
            <p><label>User name <input name="{UserNameField}" autocomplete="username" required autofocus></label></p>
            <p><label>Password <input name="{PasswordField}" type="password" autocomplete="current-password" required></label></p>
            <p><button type="submit">Sign in</button></p>
            </form>
            </main>
            </body>
            </html>
            """;
    }
}
