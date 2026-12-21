using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:account-errors>
// one static partial class per aggregate (the feature template adds a part), a sealed record per error derived from its
// kind; code = translation key (`<area>.<kebab>`), parameters typed.
public static partial class AccountErrors
{
    public sealed record NotFound(AccountId AccountId) : NotFoundError("accounts.not-found");
    public sealed record Closed(AccountId AccountId) : StateConflictError("accounts.closed");
    public sealed record NotEmpty(decimal Balance) : RuleViolationError("accounts.not-empty");
    public sealed record MaxReached(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");

    public sealed record InsufficientFunds(decimal Balance, decimal Requested)
        : RuleViolationError("accounts.insufficient-funds");

    public sealed record WithdrawalLimitExceeded(decimal Limit, decimal Requested)
        : RuleViolationError("accounts.withdrawal-limit-exceeded");

    public sealed record InvalidName(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");
    public sealed record InvalidAmount(AmountProblem Reason) : InvalidError("accounts.amount-invalid");
    public sealed record InvalidWithdrawalLimit(decimal Maximum) : InvalidError("accounts.withdrawal-limit-invalid");
}
// </snippet:account-errors>
