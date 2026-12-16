using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Customers;

// <snippet:customer-id>
// default: long identity.
/// <summary>A customer's ID: <c>long</c> identity, the default for IDs nobody needs before the insert.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);
// </snippet:customer-id>
