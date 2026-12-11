using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

/// <summary>The sanctions screening lists this name: the bank may not register the customer (422).</summary>
public sealed record CustomerSanctionedError() : DomainError("customers.sanctioned");
