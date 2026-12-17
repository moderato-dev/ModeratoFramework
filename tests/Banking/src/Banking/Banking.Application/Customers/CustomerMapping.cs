using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;

namespace Banking.Application.Customers;

/// <summary>Domain to contract.</summary>
internal static class CustomerMapping
{
    public static CustomerResponse ToResponse(this Customer customer) => new()
    {
        CustomerId = customer.Id,
        Name = customer.Name.Value,
        IsBlocked = customer.IsBlocked,
        PrimaryAccountId = customer.PrimaryAccount?.AccountId,
        Version = customer.Version,
    };
}
