namespace Moderato.Testing.Integration.TestApp;

/// <summary>What the app sees of the signed-in user.</summary>
public sealed record SignedInUser(
    string? Id,
    string? Name,
    string? TenantId,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Roles,
    bool IsTeller
);
