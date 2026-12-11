namespace Banking.Domain.Shared.Customers;

/// <summary>Why a customer name is not valid; a kebab-case <c>select</c> key in the translation.</summary>
public enum CustomerNameProblem
{
    /// <summary>Empty or white space.</summary>
    Empty,

    /// <summary>Longer than <see cref="CustomerConstants.NameMaxLength"/>.</summary>
    TooLong,

    /// <summary>Characters outside <see cref="CustomerConstants.NamePattern"/>.</summary>
    InvalidCharacters,
}
