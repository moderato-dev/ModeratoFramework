namespace Banking.Domain.Shared.Accounts;

/// <summary>Why an amount is not valid; a kebab-case <c>select</c> key in the translation.</summary>
public enum AmountProblem
{
    /// <summary>Zero or negative.</summary>
    NotPositive,

    /// <summary>More than <see cref="AccountConstants.MaxAmount"/>.</summary>
    TooLarge,

    /// <summary>Fractions of a cent.</summary>
    TooManyDecimals,
}
