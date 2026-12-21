using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Customers;

// <snippet:customer-id>
// default: long identity.
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);
// </snippet:customer-id>
