using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues.Tests.Fixtures;

/// <summary>Default: <c>long</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

/// <summary><c>int</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct BranchId(int Value);

/// <summary>
/// Guid in SQL Server order, assigned by the domain: the ID is needed before saving; the generator adds
/// <c>New(TimeProvider)</c>.
/// </summary>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct OrderId(Guid Value);

/// <summary>Natural key.</summary>
[StronglyTypedId]
public readonly partial record struct CurrencyCode(string Value);

/// <summary>Assigned by another system (ADR-0043): never an identity column, also as <c>long</c>.</summary>
[StronglyTypedId(Owner = "billing")]
public readonly partial record struct InvoiceNumber(long Value);

/// <summary>A value object: stored as its value, read back with <c>From</c> (no validation).</summary>
[ValueObject<string>]
public readonly partial record struct CustomerEmail
{
    private static InvalidCustomerEmailError? Validate(string value) =>
        value.Contains('@', StringComparison.Ordinal) ? null : new InvalidCustomerEmailError();
}

/// <summary>The email address is not valid.</summary>
public sealed record InvalidCustomerEmailError() : Moderato.Results.InvalidError("shop.email-invalid");

/// <summary>A decimal value object: its precision is set in <c>ConfigureConventions</c>.</summary>
[ValueObject<decimal>]
public readonly partial record struct InvoiceAmount
{
    private static InvalidInvoiceAmountError? Validate(decimal value) =>
        value >= 0m ? null : new InvalidInvoiceAmountError();
}

/// <summary>The amount is negative.</summary>
public sealed record InvalidInvoiceAmountError() : Moderato.Results.InvalidError("shop.invoice-amount-invalid");
