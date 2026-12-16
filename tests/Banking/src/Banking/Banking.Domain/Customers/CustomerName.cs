using System.Text.RegularExpressions;
using Banking.Domain.Shared.Customers;
using Moderato.Results;

namespace Banking.Domain.Customers;

// <snippet:customer-name>
// guard at the edge returns a Result; FromStorage skips the check.
/// <summary>A customer's name: trimmed, at most <see cref="CustomerConstants.NameMaxLength"/> characters.</summary>
public sealed partial record CustomerName
{
    private CustomerName(string value) => Value = value;

    /// <summary>The name.</summary>
    public string Value { get; }

    /// <summary>Checks <paramref name="value"/> at the edge.</summary>
    /// <param name="value">The input.</param>
    /// <returns>The name, or why it is not valid.</returns>
    public static Result<CustomerName, InvalidCustomerNameError> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return new InvalidCustomerNameError(CustomerNameProblem.Empty);
        if (trimmed.Length > CustomerConstants.NameMaxLength) return new InvalidCustomerNameError(CustomerNameProblem.TooLong);
        if (!NameRegex().IsMatch(trimmed)) return new InvalidCustomerNameError(CustomerNameProblem.InvalidCharacters);
        return new CustomerName(trimmed);
    }

    /// <summary>Rebuilds a stored name; storage only, no checks.</summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The name.</returns>
    public static CustomerName FromStorage(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value;

    [GeneratedRegex(CustomerConstants.NamePattern)]
    private static partial Regex NameRegex();
}
// </snippet:customer-name>
