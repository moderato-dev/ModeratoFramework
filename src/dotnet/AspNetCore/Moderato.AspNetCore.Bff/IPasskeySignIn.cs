using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Bff;

// Signing in without a password, by the package that adds passkeys (scoped). Not registered: no endpoint for it.
internal interface IPasskeySignIn
{
    Task<PasskeyQuestion> AskAsync(HttpContext context);

    // The user of the passkey; null: refused.
    Task<string?> CheckAsync(HttpContext context, string credential, string state);
}

// Options: the JSON for navigator.credentials. State stays on the server.
internal sealed record PasskeyQuestion(string Options, string State);
