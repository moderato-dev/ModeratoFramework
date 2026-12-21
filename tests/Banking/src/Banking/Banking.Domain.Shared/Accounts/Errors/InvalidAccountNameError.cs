using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

// <snippet:invalid-account-name-error>
// one sealed record per error, derived from its kind; code = translation key (`<area>.<kebab>`), parameters typed.
/// <summary>The account name is not valid.</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidAccountNameError(AccountNameProblem Reason) : InvalidError("accounts.name-invalid");
// </snippet:invalid-account-name-error>
