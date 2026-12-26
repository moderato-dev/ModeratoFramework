using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Bff;

// The order of the steps is the framework's (ADR-0069).
internal enum SignInStepOrder
{
    SecondStep = 100,
    ChangePassword = 200,
    SetUpSecondStep = 300,
}

// A step between the sign-in method and the session. A feature package registers its own (scoped); the page with the
// same name comes from its web package.
internal interface ISignInStep
{
    SignInStepOrder Order { get; }

    string Name { get; }

    Task<bool> IsNeededAsync(SignInFlow flow, CancellationToken ct);

    // What its page shows, as JSON.
    Task<object?> DescribeAsync(SignInFlow flow, CancellationToken ct);

    Task<SignInStepResult> CompleteAsync(HttpContext context, SignInFlow flow, JsonElement input, CancellationToken ct);
}

// Refusal: the step is not done and the user stays on it.
internal sealed record SignInStepResult(SignInFlow Flow, IResult? Refusal = null)
{
    // False: the step goes on, with a next question to the user.
    public bool IsDone { get; init; } = true;

    // What the page shows with that question; null: what the step describes.
    public object? Data { get; init; }
}

// Registered by the package that asks for the second step. Without it an account that has one cannot sign in.
internal sealed record SecondStepSupport;
