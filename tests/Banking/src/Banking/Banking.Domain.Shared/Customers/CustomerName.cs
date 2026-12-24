using System.Text.RegularExpressions;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Contracts;
using Moderato.StronglyTypedValues;

namespace Banking.Domain.Shared.Customers;

// <snippet:customer-name>
// generated value object: Create normalizes and validates into a Result, From skips the check (storage).
[ValueObject<string>]
public readonly partial record struct CustomerName
{
    private static CustomerErrors.InvalidName? Validate(string value)
    {
        if (value.Length == 0)
            return new CustomerErrors.InvalidName(CustomerNameProblem.Empty);

        // <snippet-hide> TooLong, InvalidCharacters: the same shape
        if (value.Length > StringLengths.Name)
            return new CustomerErrors.InvalidName(CustomerNameProblem.TooLong);

        if (!NameRegex().IsMatch(value))
            return new CustomerErrors.InvalidName(CustomerNameProblem.InvalidCharacters);

        // </snippet-hide>

        return null;
    }

    private static string Normalize(string value) => value.Trim();

    [GeneratedRegex(CustomerConstants.NamePattern)]
    private static partial Regex NameRegex();
}
// </snippet:customer-name>
