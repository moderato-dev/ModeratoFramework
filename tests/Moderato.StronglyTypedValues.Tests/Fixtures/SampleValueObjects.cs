using Moderato.Results;

namespace Moderato.StronglyTypedValues.Tests.Fixtures;

/// <summary>Trimmed and lower-cased, then checked: at most 254 characters with an <c>@</c>.</summary>
[ValueObject<string>]
public readonly partial record struct EmailAddress
{
    private static InvalidEmailAddressError? Validate(string value) =>
        value.Length is > 0 and <= 254 && value.Contains('@', StringComparison.Ordinal)
            ? null
            : new InvalidEmailAddressError();

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "Email addresses are shown and compared in lower case.")]
    private static string Normalize(string value) => value.Trim().ToLowerInvariant();
}

/// <summary>The email address is not valid.</summary>
public sealed record InvalidEmailAddressError() : InvalidError("tests.email-invalid");

/// <summary>A positive amount with at most two decimals.</summary>
[ValueObject<decimal>]
public readonly partial record struct Price
{
    private static InvalidPriceError? Validate(decimal value) =>
        value > 0m && decimal.Round(value, 2) == value ? null : new InvalidPriceError(value);
}

/// <summary>The price is not positive or has more than two decimals.</summary>
/// <param name="Actual">The rejected amount.</param>
public sealed record InvalidPriceError(decimal Actual) : InvalidError("tests.price-invalid");

/// <summary>A date of birth after 1900.</summary>
[ValueObject<DateOnly>]
public readonly partial record struct BirthDate
{
    private static InvalidBirthDateError? Validate(DateOnly value) =>
        value.Year > 1900 ? null : new InvalidBirthDateError();
}

/// <summary>The date of birth is not after 1900.</summary>
public sealed record InvalidBirthDateError() : InvalidError("tests.birth-date-invalid");

/// <summary>A contract carrying value objects, as an API body or a message.</summary>
/// <param name="Email">Required.</param>
/// <param name="Price">Required.</param>
/// <param name="BirthDate">Optional.</param>
public sealed record Signup(EmailAddress Email, Price Price, BirthDate? BirthDate);
