using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Bff;

// The order of the steps is the framework's (ADR-0069).
internal enum SignInStepOrder
{
    ChangePassword = 200,
    Consent = 400,
}

// A step between the sign-in method and the session. A feature package registers its own (scoped); the page with the
// same name comes from its web package.
internal interface ISignInStep
{
    SignInStepOrder Order { get; }

    string Name { get; }

    Task<bool> IsNeededAsync(SignInFlow flow, CancellationToken ct);

    // What its page shows, as JSON.
    object? Describe(SignInFlow flow);

    Task<SignInStepResult> CompleteAsync(HttpContext context, SignInFlow flow, JsonElement input, CancellationToken ct);
}

// Refusal: the step is not done and the user stays on it.
internal sealed record SignInStepResult(SignInFlow Flow, IResult? Refusal = null);
