using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

public union CloseAccountError(AccountErrors.NotFound, AccountErrors.NotEmpty, ConcurrencyConflictError);
