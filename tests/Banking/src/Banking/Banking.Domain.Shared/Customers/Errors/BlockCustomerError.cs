using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

// <snippet:block-customer-error>
// a use case without a rule error.
public union BlockCustomerError(CustomerErrors.NotFound, ConcurrencyConflictError);
// </snippet:block-customer-error>
