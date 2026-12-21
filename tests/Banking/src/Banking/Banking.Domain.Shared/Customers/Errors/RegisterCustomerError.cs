namespace Banking.Domain.Shared.Customers.Errors;

public union RegisterCustomerError(CustomerErrors.InvalidName, CustomerErrors.Sanctioned);
