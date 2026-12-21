using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;

namespace Banking.Domain.Tests;

// <snippet:stored-customers>
// a stored aggregate to build on; add a factory per state you need.
/// <summary>Stored customers to build on.</summary>
internal static class StoredCustomers
{
    public static readonly CustomerId Id = new(7);

    public static Customer Active(string? onlineBankingUserId = null) =>
        Customer.FromStorage(
            Id,
            CustomerName.From("Ada Lovelace"),
            onlineBankingUserId,
            isBlocked: false,
            primaryAccount: null,
            version: 1);
}
// </snippet:stored-customers>
