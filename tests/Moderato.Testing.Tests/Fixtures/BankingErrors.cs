// A C# 15 union is a struct with compiler-generated members: CA1815 (equality) does not fit it.
#pragma warning disable CA1815

using Moderato.Results;

namespace Moderato.Testing.Tests.Fixtures;

public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");

public sealed record CustomerBlockedError(long CustomerId) : DomainError("accounts.customer-blocked");

public sealed record CustomerNotFoundError(long CustomerId) : DomainError("customers.not-found");

public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);

public union OpenAccountError(CustomerNotFoundError, MaxAccountsReachedError, CustomerBlockedError);

/// <summary>A union in a union: <see cref="DomainError.From{TError}"/> unwraps both levels.</summary>
public union NestedError(OpenAccountRuleError, CustomerNotFoundError);
