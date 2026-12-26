using Moderato.Modules.Identity.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Passkeys;

// Not Identity's SignInManager methods for passkeys: they keep the challenge in a cookie of Identity, which this app
// does not have. Here the caller keeps the state.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class PasskeyAccounts(
    IPasskeyHandler<IdentityModuleUser> handler,
    UserManager<IdentityModuleUser> users,
    IdentityModuleDbContext db,
    PasskeySettings settings,
    ILogger<PasskeyAccounts> logger
) : IPasskeyAccounts
{
    public const int MaxNameLength = 100;

    public bool IsSecondStep => settings.Use == PasskeyUse.SecondStep;

    public async Task<PasskeyQuestion> AskNewAsync(IdentityModuleUser user, HttpContext context)
    {
        var created = await handler.MakeCreationOptionsAsync(
            new PasskeyUserEntity
            {
                Id = user.Id.ToString(null, CultureInfo.InvariantCulture),
                Name = user.UserName ?? user.DisplayName,
                DisplayName = user.DisplayName,
            },
            context);
        return new PasskeyQuestion(created.CreationOptionsJson, created.AttestationState ?? "");
    }

    public async Task<bool> AddAsync(
        IdentityModuleUser user,
        HttpContext context,
        string credential,
        string state,
        string? name)
    {
        var result = await handler.PerformAttestationAsync(new PasskeyAttestationContext
        {
            HttpContext = context,
            CredentialJson = credential,
            AttestationState = state,
        });
        if (result is not { Succeeded: true, Passkey: { IsUserVerified: true } passkey })
        {
            LogRefused(logger, result.Failure);
            return false;
        }

        passkey.Name = NameOf(name);
        return result.UserEntity?.Id == user.Id.ToString(null, CultureInfo.InvariantCulture)
            && (await users.AddOrUpdatePasskeyAsync(user, passkey)).Succeeded;
    }

    public Task<PasskeyQuestion> AskAsync(IdentityModuleUser user, HttpContext context) =>
        AskAnyoneAsync(user, context);

    public async Task<PasskeyQuestion> AskAnyoneAsync(IdentityModuleUser? user, HttpContext context)
    {
        var asked = await handler.MakeRequestOptionsAsync(user, context);
        return new PasskeyQuestion(asked.RequestOptionsJson, asked.AssertionState ?? "");
    }

    public async Task<bool> CheckAsync(
        IdentityModuleUser user,
        HttpContext context,
        string credential,
        string state) => (await CheckAsync(context, credential, state))?.Id == user.Id;

    // Null: refused.
    public async Task<IdentityModuleUser?> CheckAsync(HttpContext context, string credential, string state)
    {
        var result = await handler.PerformAssertionAsync(new PasskeyAssertionContext
        {
            HttpContext = context,
            CredentialJson = credential,
            AssertionState = state,
        });
        if (result is not { Succeeded: true, Passkey: { IsUserVerified: true } passkey, User: { } user })
        {
            LogRefused(logger, result.Failure);
            return null;
        }

        // The counter of the authenticator shows a copied passkey: without it stored, no sign-in.
        return (await users.AddOrUpdatePasskeyAsync(user, passkey)).Succeeded ? user : null;
    }

    public Task<IList<UserPasskeyInfo>> ListAsync(IdentityModuleUser user) => users.GetPasskeysAsync(user);

    // Not saved yet; false: not a passkey of this user.
    public async Task<bool> RemoveAsync(IdentityModuleUser user, byte[] credentialId, CancellationToken ct)
    {
        var passkey = await db.UserPasskeys.SingleOrDefaultAsync(
            row => row.UserId == user.Id && row.CredentialId == credentialId,
            ct);
        if (passkey is null)
            return false;

        db.UserPasskeys.Remove(passkey);
        return true;
    }

    private static string? NameOf(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        return trimmed.Length == 0 ? null : trimmed[..Math.Min(trimmed.Length, MaxNameLength)];
    }

    // The user only sees that it did not work; a wrong address of the app shows here.
    [LoggerMessage(Level = LogLevel.Information, Message = "A passkey was refused")]
    private static partial void LogRefused(ILogger logger, Exception? reason);
}
