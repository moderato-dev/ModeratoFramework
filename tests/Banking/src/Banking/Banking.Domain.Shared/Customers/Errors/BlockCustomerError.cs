using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

// <snippet:block-customer-error>
// a use case without a rule error.
/// <summary>Why blocking a customer fails.</summary>
public union BlockCustomerError(CustomerNotFoundError, ConcurrencyConflictError);
// </snippet:block-customer-error>
