using Moderato.Results;

namespace Moderato.Localization.Tests.Fixtures;

// Sample errors as a Banking.Domain.Shared project declares them; the generator derives keys and parameters from them.
public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");

public sealed record InvalidAccountNameError(AccountNameProblem Reason) : DomainError("accounts.name-invalid");

public sealed record CustomerNotFoundError(long CustomerId) : DomainError("customers.not-found");

public enum AccountNameProblem
{
    Empty,
    TooLong,
    InvalidCharacters,
}
