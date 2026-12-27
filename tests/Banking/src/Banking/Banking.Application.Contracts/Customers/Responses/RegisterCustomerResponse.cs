using Banking.Domain.Shared.Customers;

namespace Banking.Application.Contracts.Customers.Responses;

/// <summary>The registered customer.</summary>
public sealed record RegisterCustomerResponse
{
    /// <summary>The new customer's ID.</summary>
    /// <example>42</example>
    public required CustomerId CustomerId { get; init; }
}
