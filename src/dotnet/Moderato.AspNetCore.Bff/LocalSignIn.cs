using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

internal sealed record LocalAccount(
    string Id,
    string Name,
    string? Email,
    IReadOnlyList<string> Roles
)
{
    public string? SecurityStamp { get; init; }
}

internal sealed record LocalSignInOutcome(LocalAccount? Account, string? FailureReason)
{
    // The user of the refused account; null for a success or an unknown user.
    public string? UserId { get; init; }
}

internal sealed record PasswordRefusal(string Code, string Description);

internal sealed record PasswordChange(IReadOnlyList<PasswordRefusal> Refusals, string? SecurityStamp);

internal abstract class LocalSignIn
{
    public abstract string NormalizeUserName(string userName);

    public abstract Task<LocalSignInOutcome> CheckPasswordAsync(string userName, string password);

    // The account of a sign-in under way; null: blocked, deleted, or its password was changed in the meantime.
    public abstract Task<LocalAccount?> FindAsync(string userId, string? securityStamp);

    // The account of a sign-in without a password; null: it may not sign in now.
    public abstract Task<LocalAccount?> FindForPasskeyAsync(string userId);

    public abstract Task<bool> MustChangePasswordAsync(string userId);

    public abstract Task<PasswordChange> ChangePasswordAsync(string userId, string newPassword);
}

// Signs in nothing itself: the BFF endpoint signs the session cookie.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class LocalSignIn<TUser>(
    SignInManager<TUser> signIn,
    SecondStepSupport? secondStep = null
) : LocalSignIn
    where TUser : class
{
    private const string UnchangedPassword = "PasswordUnchanged";

    public override string NormalizeUserName(string userName) => signIn.UserManager.NormalizeName(userName) ?? "";

    public override async Task<LocalSignInOutcome> CheckPasswordAsync(string userName, string password)
    {
        if (userName.Length == 0 || password.Length == 0)
            return new LocalSignInOutcome(null, "empty");

        if (await signIn.UserManager.FindByNameAsync(userName) is not { } user)
        {
            HashAnyway(password);
            return new LocalSignInOutcome(null, "unknown-user");
        }

        // Before the check: the attempt that locks the account is hashed by Identity itself.
        var isHashed = !await IsLockedOutAsync(user) && await signIn.UserManager.HasPasswordAsync(user);
        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!isHashed || result.IsNotAllowed)
            HashAnyway(password);

        if (!result.Succeeded)
            return await RefusedAsync(
                user,
                result.IsLockedOut ? "locked-out" : result.IsNotAllowed ? "not-allowed" : "wrong-password");

        // No package that asks for the second step: refuse rather than skip it.
        if (secondStep is null
            && signIn.UserManager.SupportsUserTwoFactor
            && await signIn.UserManager.GetTwoFactorEnabledAsync(user))
            return await RefusedAsync(user, "two-factor-unsupported");

        return new LocalSignInOutcome(await AccountAsync(user), null);
    }

    public override async Task<LocalAccount?> FindAsync(string userId, string? securityStamp) =>
        await signIn.UserManager.FindByIdAsync(userId) is { } user
        && await signIn.CanSignInAsync(user)
        && await SecurityStampAsync(user) == securityStamp
            ? await AccountAsync(user)
            : null;

    public override async Task<LocalAccount?> FindForPasskeyAsync(string userId) =>
        await signIn.UserManager.FindByIdAsync(userId) is { } user
        && await signIn.CanSignInAsync(user)
        && !await IsLockedOutAsync(user)
            ? await AccountAsync(user)
            : null;

    public override async Task<bool> MustChangePasswordAsync(string userId) =>
        await signIn.UserManager.FindByIdAsync(userId) is IOneTimePasswordAccount { HasOneTimePassword: true };

    public override async Task<PasswordChange> ChangePasswordAsync(string userId, string newPassword)
    {
        var users = signIn.UserManager;
        var user = await users.FindByIdAsync(userId)
            ?? throw new InvalidOperationException("The account of this sign-in is gone.");
        if (newPassword.Length > 0 && await users.CheckPasswordAsync(user, newPassword))
            return new PasswordChange([new PasswordRefusal(UnchangedPassword, "Choose another password.")], null);

        // Cleared first: Identity stores the user together with the new password.
        var oneTime = user as IOneTimePasswordAccount;
        oneTime?.HasOneTimePassword = false;
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, newPassword);
        if (result.Succeeded)
            return new PasswordChange([], await SecurityStampAsync(user));

        oneTime?.HasOneTimePassword = true;
        return new PasswordChange(
            [.. result.Errors.Select(error => new PasswordRefusal(error.Code, error.Description))],
            null);
    }

    private async Task<bool> IsLockedOutAsync(TUser user) =>
        signIn.UserManager.SupportsUserLockout && await signIn.UserManager.IsLockedOutAsync(user);

    // A refusal without a password check must cost the same time as a wrong password (no account enumeration by
    // timing).
    private void HashAnyway(string password)
    {
        var hasher = signIn.UserManager.PasswordHasher;
        var stranger = (TUser)RuntimeHelpers.GetUninitializedObject(typeof(TUser));
        _ = hasher.HashPassword(stranger, password);
    }

    private async Task<LocalAccount> AccountAsync(TUser user)
    {
        var principal = await signIn.CreateUserPrincipalAsync(user);
        var claimTypes = signIn.Options.ClaimsIdentity;
        var id = await signIn.UserManager.GetUserIdAsync(user);
        return new LocalAccount(
            id,
            await signIn.UserManager.GetUserNameAsync(user) ?? id,
            principal.FindFirst(claimTypes.EmailClaimType)?.Value,
            [.. principal.FindAll(claimTypes.RoleClaimType).Select(claim => claim.Value)])
        {
            SecurityStamp = await SecurityStampAsync(user),
        };
    }

    private async Task<string?> SecurityStampAsync(TUser user) =>
        signIn.UserManager.SupportsUserSecurityStamp ? await signIn.UserManager.GetSecurityStampAsync(user) : null;

    private async Task<LocalSignInOutcome> RefusedAsync(TUser user, string reason) =>
        new(null, reason) { UserId = await signIn.UserManager.GetUserIdAsync(user) };
}

// Authenticates nothing (the session cookie does): only its challenge redirects to the sign-in page.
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
            SignInPage.UrlOf(Request, properties.RedirectUri ?? "/", SessionTenants.RequestedIn(properties)));
        return Task.CompletedTask;
    }
}
