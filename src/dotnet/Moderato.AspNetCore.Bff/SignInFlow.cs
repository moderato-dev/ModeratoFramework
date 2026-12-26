namespace Moderato.AspNetCore.Bff;

// A sign-in under way, kept on the server: nobody is signed in until every step is done. UserId is set once the
// password was right.
internal sealed record SignInFlow(
    string ReturnUrl,
    string? RequestedTenant,
    string UserName
)
{
    public string? UserId { get; init; }

    // A password reset or a block by someone else ends the flow.
    public string? SecurityStamp { get; init; }

    public IReadOnlyList<string> CompletedSteps { get; init; } = [];

    // What the step under way must remember, for example the challenge it sent; gone when the step is done.
    public string? StepState { get; init; }
}
