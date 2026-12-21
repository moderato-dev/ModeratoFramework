using System.Text.RegularExpressions;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Customers;

// <snippet:customer-name>
// generated value object: Create normalizes and validates into a Result, From skips the check (storage).
/// <summary>A customer's name: trimmed, at most <see cref="StringLengths.Name"/> characters.</summary>
[ValueObject<string>]
public readonly partial record struct CustomerName
{
    private static InvalidCustomerNameError? Validate(string value)
    {
        if (value.Length == 0)
            return new InvalidCustomerNameError(CustomerNameProblem.Empty);
        if (value.Length > StringLengths.Name)
            return new InvalidCustomerNameError(CustomerNameProblem.TooLong);
        if (!NameRegex().IsMatch(value))
            return new InvalidCustomerNameError(CustomerNameProblem.InvalidCharacters);

        return null;
    }

    private static string Normalize(string value) => value.Trim();

    [GeneratedRegex(CustomerConstants.NamePattern)]
    private static partial Regex NameRegex();
}
// </snippet:customer-name>
