using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues.Tests.Fixtures;

/// <summary>Default: <c>long</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

/// <summary><c>int</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct BranchId(int Value);

/// <summary>Guid in SQL Server order, assigned by the domain: the ID is needed before saving; the generator adds <c>New(TimeProvider)</c>.</summary>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct OrderId(Guid Value);

/// <summary>Natural key.</summary>
[StronglyTypedId]
public readonly partial record struct CurrencyCode(string Value);
