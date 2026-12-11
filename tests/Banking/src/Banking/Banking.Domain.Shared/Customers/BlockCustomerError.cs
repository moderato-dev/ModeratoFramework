using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

/// <summary>Why blocking a customer fails.</summary>
public union BlockCustomerError(CustomerNotFoundError, ConcurrencyConflictError);
