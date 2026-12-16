using Moderato.Ids;

namespace Moderato.EntityFrameworkCore.Ids.Tests.Fixtures;

/// <summary>Default: <c>long</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

/// <summary><c>int</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct BranchId(int Value);

/// <summary>Guid v7, assigned by the domain: the ID is needed before saving.</summary>
[StronglyTypedId]
public readonly partial record struct OrderId(Guid Value)
{
    /// <summary>Creates a new time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>A new ID.</returns>
    public static OrderId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));
}

/// <summary>Natural key.</summary>
[StronglyTypedId]
public readonly partial record struct CurrencyCode(string Value);
