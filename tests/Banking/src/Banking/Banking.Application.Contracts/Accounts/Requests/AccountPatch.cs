namespace Banking.Application.Contracts.Accounts.Requests;

/// <summary>
/// The patchable settings of an account (<c>PATCH</c>, JSON Patch with a <c>test</c> before every <c>replace</c>).
/// Filled from the current state; the patched copy is checked again by the domain.
/// </summary>
public sealed record AccountPatch
{
    /// <summary>The name.</summary>
    /// <example>Holiday savings</example>
    public required string Name { get; init; }

    /// <summary>The most the holder can withdraw at once, in euro.</summary>
    /// <example>1000</example>
    public required decimal WithdrawalLimit { get; init; }
}
