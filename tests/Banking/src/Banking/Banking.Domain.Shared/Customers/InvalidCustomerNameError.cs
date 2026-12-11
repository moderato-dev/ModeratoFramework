using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

/// <summary>The customer name is not valid (400 on the field).</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidCustomerNameError(CustomerNameProblem Reason) : DomainError("customers.name-invalid");
