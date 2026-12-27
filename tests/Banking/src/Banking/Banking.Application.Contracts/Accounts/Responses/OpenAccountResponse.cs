using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Contracts.Accounts.Responses;

// <snippet:open-account-response keep-docs>
/// <summary>The opened account.</summary>
public sealed record OpenAccountResponse
{
    /// <summary>The new account's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required AccountId AccountId { get; init; } // typed in code, a plain string on the wire
}
// </snippet:open-account-response>
