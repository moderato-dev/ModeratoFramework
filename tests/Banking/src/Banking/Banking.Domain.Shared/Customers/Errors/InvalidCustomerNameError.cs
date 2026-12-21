using Moderato.Results;

namespace Banking.Domain.Shared.Customers.Errors;

/// <summary>The customer name is not valid.</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidCustomerNameError(CustomerNameProblem Reason) : InvalidError("customers.name-invalid");
