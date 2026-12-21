using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

public union RenameAccountError(
    AccountErrors.InvalidName,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    StaleVersionError,
    ConcurrencyConflictError);
