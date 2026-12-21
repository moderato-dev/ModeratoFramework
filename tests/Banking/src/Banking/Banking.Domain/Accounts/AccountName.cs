using System.Text.RegularExpressions;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Domain.Accounts;

public sealed partial record AccountName
{
    private AccountName(string value) => Value = value;

    public string Value { get; }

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

    public static AccountName FromStorage(string value) => new(value);
    public override string ToString() => Value;

    [GeneratedRegex(AccountConstants.NamePattern)]
    private static partial Regex NameRegex();
}
