using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Bff;

namespace Moderato.Modules.Identity.Passkeys;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PasskeySignIn(
    PasskeyAccounts passkeys
) : IPasskeySignIn
{
    // Without a user: the browser offers the passkeys it has for this app, and nobody learns who has an account.
    public Task<PasskeyQuestion> AskAsync(HttpContext context) => passkeys.AskAnyoneAsync(null, context);

    public async Task<string?> CheckAsync(HttpContext context, string credential, string state) =>
        (await passkeys.CheckAsync(context, credential, state))?.Id.ToString(null, CultureInfo.InvariantCulture);
}
