using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>The account name is not valid (400 on the field).</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidAccountNameError(AccountNameProblem Reason) : DomainError("accounts.name-invalid");
