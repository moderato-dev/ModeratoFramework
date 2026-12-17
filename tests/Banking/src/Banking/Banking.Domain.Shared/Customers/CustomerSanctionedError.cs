using Moderato.Results;

namespace Banking.Domain.Shared.Customers;

/// <summary>The sanctions screening lists this name: the bank may not register the customer.</summary>
public sealed record CustomerSanctionedError() : RuleViolationError("customers.sanctioned");
