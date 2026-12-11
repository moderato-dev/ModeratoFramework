namespace Banking.Domain.Shared.Accounts;

/// <summary>Why an account name is not valid; a kebab-case <c>select</c> key in the translation.</summary>
public enum AccountNameProblem
{
    /// <summary>Empty or white space.</summary>
    Empty,

    /// <summary>Longer than <see cref="AccountConstants.NameMaxLength"/>.</summary>
    TooLong,

    /// <summary>Characters outside <see cref="AccountConstants.NamePattern"/>.</summary>
    InvalidCharacters,
}
