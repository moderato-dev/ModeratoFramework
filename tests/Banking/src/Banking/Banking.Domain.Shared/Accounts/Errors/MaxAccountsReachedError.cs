using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:max-accounts-reached-error>
/// <summary>The customer already has the most open accounts allowed.</summary>
/// <param name="Actual">Open accounts after this one.</param>
/// <param name="Maximum">The limit, <see cref="AccountConstants.MaxAccountsPerCustomer"/>.</param>
public sealed record MaxAccountsReachedError(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");
// </snippet:max-accounts-reached-error>
