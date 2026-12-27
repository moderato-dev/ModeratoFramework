using System.Text.Json.Serialization;

namespace Banking.Application.Contracts.Accounts.Queries;

/// <summary>The columns a customer's accounts can be sorted on; the first is the default.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AccountSort>))]
public enum AccountSort
{
    /// <summary>When the account was opened.</summary>
    OpenedAt,

    /// <summary>The money on the account.</summary>
    Balance,
}
