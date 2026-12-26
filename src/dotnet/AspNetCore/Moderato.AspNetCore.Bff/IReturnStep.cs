using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Bff;

// A question before the browser goes back to a page of a package, signed in or not: consent for a client. The package
// registers it (scoped) and keeps the answer.
internal interface IReturnStep
{
    // Null: the page the browser goes back to has nothing to ask (any more).
    Task<SignInState?> FindAsync(HttpContext context, string returnUrl);

    Task<ReturnStepResult> CompleteAsync(HttpContext context, string returnUrl, JsonElement input);

    // The user starts again: a question of a sign-in that is under way is over.
    Task ForgetAsync(HttpContext context) => Task.CompletedTask;
}

// Refusal: the answer cannot be used and the user stays on the step.
internal sealed record ReturnStepResult(SignInState? State, IResult? Refusal = null);
