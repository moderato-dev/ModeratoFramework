using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

// <snippet:max-accounts-reached-error>
/// <summary>The customer already has the most open accounts allowed (422).</summary>
/// <param name="Actual">Open accounts after this one.</param>
/// <param name="Maximum">The limit, <see cref="AccountConstants.MaxAccountsPerCustomer"/>.</param>
public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");
// </snippet:max-accounts-reached-error>
