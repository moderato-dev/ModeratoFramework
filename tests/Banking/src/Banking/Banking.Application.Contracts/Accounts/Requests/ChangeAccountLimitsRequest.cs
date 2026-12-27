namespace Banking.Application.Contracts.Accounts.Requests;

/// <summary>New account limits.</summary>
public sealed record ChangeAccountLimitsRequest
{
    /// <summary>The most open accounts of one customer, 1 to 100; none = follow the default again.</summary>
    /// <example>5</example>
    public int? MaxAccountsPerCustomer { get; init; }
}
