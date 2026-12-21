namespace Banking.Domain.Shared.Customers.Errors;

/// <summary>Why registering a customer fails.</summary>
public union RegisterCustomerError(CustomerErrors.InvalidName, CustomerErrors.Sanctioned);
