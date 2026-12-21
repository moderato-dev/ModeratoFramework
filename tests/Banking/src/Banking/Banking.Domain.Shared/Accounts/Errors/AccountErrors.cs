using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:account-errors>
// one static partial class per aggregate (the feature template adds a part), a sealed record per error derived from its
// kind; code = translation key (`<area>.<kebab>`), parameters typed.
/// <summary>The errors of an account.</summary>
public static partial class AccountErrors
{
    /// <summary>No account with this ID, or one the caller may not know about.</summary>
    /// <param name="AccountId">The ID asked for.</param>
    public sealed record NotFound(AccountId AccountId) : NotFoundError("accounts.not-found");

    /// <summary>A closed account takes no deposits, withdrawals or changes.</summary>
    /// <param name="AccountId">The closed account.</param>
    public sealed record Closed(AccountId AccountId) : StateConflictError("accounts.closed");

    /// <summary>An account with money on it cannot be closed.</summary>
    /// <param name="Balance">The balance left.</param>
    public sealed record NotEmpty(decimal Balance) : RuleViolationError("accounts.not-empty");

    /// <summary>The customer already has the most open accounts allowed.</summary>
    /// <param name="Actual">Open accounts after this one.</param>
    /// <param name="Maximum">The limit, <see cref="AccountConstants.MaxAccountsPerCustomer"/>.</param>
    public sealed record MaxReached(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");

    /// <summary>The withdrawal is larger than the balance.</summary>
    /// <param name="Balance">The balance.</param>
    /// <param name="Requested">The amount asked for.</param>
    public sealed record InsufficientFunds(decimal Balance, decimal Requested)
        : RuleViolationError("accounts.insufficient-funds");

    /// <summary>The withdrawal is larger than the account's withdrawal limit.</summary>
    /// <param name="Limit">The limit.</param>
    /// <param name="Requested">The amount asked for.</param>
    public sealed record WithdrawalLimitExceeded(decimal Limit, decimal Requested)
        : RuleViolationError("accounts.withdrawal-limit-exceeded");

    /// <summary>The account name is not valid.</summary>
    /// <param name="Reason">What is wrong.</param>
    public sealed record InvalidName(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");

    /// <summary>The amount is not valid.</summary>
    /// <param name="Reason">What is wrong.</param>
    public sealed record InvalidAmount(AmountProblem Reason) : InvalidError("accounts.amount-invalid");

    /// <summary>The withdrawal limit is not between one cent and <paramref name="Maximum"/>.</summary>
    /// <param name="Maximum">The highest limit, <see cref="AccountConstants.MaxWithdrawalLimit"/>.</param>
    public sealed record InvalidWithdrawalLimit(decimal Maximum) : InvalidError("accounts.withdrawal-limit-invalid");
}
// </snippet:account-errors>
