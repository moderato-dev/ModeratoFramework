using Banking.Application.Contracts.Customers.Responses;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Contracts.Customers.Queries;

// <snippet:get-customer-query>
/// <summary>A customer. Another tenant's customer is not found.</summary>
/// <param name="CustomerId">The customer.</param>
public sealed record GetCustomerQuery(
    CustomerId CustomerId
) : IQuery<Result<CustomerResponse, CustomerErrors.NotFound>>;
// </snippet:get-customer-query>
