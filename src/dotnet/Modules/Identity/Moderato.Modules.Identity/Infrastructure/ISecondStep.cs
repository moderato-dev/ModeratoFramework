using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Bff;

namespace Moderato.Modules.Identity.Infrastructure;

// The second step of an account, by the package that adds it. Nothing is saved: the caller saves the user.
internal interface ISecondStep
{
    // The recovery codes to show, when the app has them and the account had none.
    Task<IReadOnlyList<string>?> TurnOnAsync(IdentityModuleUser user, CancellationToken ct);

    // After the last passkey is gone: off, unless the account has an authenticator app.
    Task TurnOffWithoutAuthenticatorAsync(IdentityModuleUser user, CancellationToken ct);
}

// The passkeys of an account, by the package that adds them.
internal interface IPasskeyAccounts
{
    // False: a passkey is a full sign-in instead.
    bool IsSecondStep { get; }

    Task<PasskeyQuestion> AskNewAsync(IdentityModuleUser user, HttpContext context);

    // Not saved yet; false: refused.
    Task<bool> AddAsync(IdentityModuleUser user, HttpContext context, string credential, string state, string? name);

    Task<PasskeyQuestion> AskAsync(IdentityModuleUser user, HttpContext context);

    Task<bool> CheckAsync(IdentityModuleUser user, HttpContext context, string credential, string state);
}
