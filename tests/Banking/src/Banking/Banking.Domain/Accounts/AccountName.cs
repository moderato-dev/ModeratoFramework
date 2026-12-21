using System.Text.RegularExpressions;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Domain.Accounts;

/// <summary>An account's name: trimmed, at most <see cref="StringLengths.Name"/> characters.</summary>
public sealed partial record AccountName
{
    private AccountName(string value) => Value = value;

    /// <summary>The name.</summary>
    public string Value { get; }

    /// <summary>Checks <paramref name="value"/> at the edge.</summary>
    /// <param name="value">The input.</param>
    /// <returns>The name, or why it is not valid.</returns>
    public static Result<AccountName, AccountErrors.InvalidName> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new AccountErrors.InvalidName(AccountNameProblem.Empty);

        if (trimmed.Length > StringLengths.Name)
            return new AccountErrors.InvalidName(AccountNameProblem.TooLong);

        if (!NameRegex().IsMatch(trimmed))
            return new AccountErrors.InvalidName(AccountNameProblem.InvalidCharacters);

        return new AccountName(trimmed);
    }

    /// <summary>Rebuilds a stored name; storage only, no checks.</summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The name.</returns>
    public static AccountName FromStorage(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value;

    [GeneratedRegex(AccountConstants.NamePattern)]
    private static partial Regex NameRegex();
}
