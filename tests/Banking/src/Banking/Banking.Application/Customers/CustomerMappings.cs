using Banking.Application.Contracts.Customers.Responses;
using Banking.Domain.Customers;

namespace Banking.Application.Customers;

public static class CustomerMappings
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
