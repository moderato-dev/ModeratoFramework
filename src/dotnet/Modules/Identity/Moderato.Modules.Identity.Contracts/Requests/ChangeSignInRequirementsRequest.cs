namespace Moderato.Modules.Identity.Contracts.Requests;

/// <summary>Changes which roles need a second step.</summary>
public sealed record ChangeSignInRequirementsRequest
{
    /// <summary>The keys of every role that needs one, those of the app included.</summary>
    /// <example>["teller"]</example>
    public required IReadOnlyList<string> SecondStepRoles { get; init; }
}
