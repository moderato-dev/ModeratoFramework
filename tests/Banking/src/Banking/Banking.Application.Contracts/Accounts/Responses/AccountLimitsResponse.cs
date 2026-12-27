using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Responses;

/// <summary>The account limits that apply to this tenant now.</summary>
public sealed record AccountLimitsResponse
{
    /// <summary>The most open accounts of one customer.</summary>
    /// <example>5</example>
    public required int MaxAccountsPerCustomer { get; init; }

    /// <summary>Who set the maximum, and who locked it.</summary>
    public required SettingOrigin MaxAccountsPerCustomerOrigin { get; init; }

    /// <summary>The highest maximum this tenant may set.</summary>
    /// <example>100</example>
    public required int HighestMaxAccountsPerCustomer { get; init; }
}
