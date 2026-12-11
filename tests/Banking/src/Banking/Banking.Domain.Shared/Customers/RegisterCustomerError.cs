namespace Banking.Domain.Shared.Customers;

/// <summary>Why registering a customer fails.</summary>
public union RegisterCustomerError(InvalidCustomerNameError, CustomerSanctionedError);
