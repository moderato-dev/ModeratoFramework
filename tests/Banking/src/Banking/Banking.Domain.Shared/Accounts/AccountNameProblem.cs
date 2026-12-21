namespace Banking.Domain.Shared.Accounts;

// <snippet:account-name-problem>
// the reason of an error is an enum; its camelCase name is a `select` key in the translation.
/// <summary>Why an account name is not valid; a camelCase <c>select</c> key in the translation.</summary>
public enum AccountNameProblem
{
    /// <summary>Empty or white space.</summary>
    Empty,

    /// <summary>Longer than <see cref="Moderato.Contracts.StringLengths.Name"/>.</summary>
    TooLong,

    /// <summary>Characters outside <see cref="AccountConstants.NamePattern"/>.</summary>
    InvalidCharacters,
}
// </snippet:account-name-problem>
