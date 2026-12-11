using Moderato.Ids;

namespace Banking.Domain.Shared.Customers;

/// <summary>A customer's ID: <c>long</c> identity, the default for IDs nobody needs before the insert.</summary>
[Id]
public readonly partial record struct CustomerId(long Value);
