namespace Moderato.Ids.Tests.Fixtures;

/// <summary>Default: <c>long</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

/// <summary>Guid v7: the ID is needed before saving.</summary>
[StronglyTypedId]
public readonly partial record struct AccountId(Guid Value)
{
    /// <summary>Creates a new time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>A new ID.</returns>
    public static AccountId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));
}

/// <summary><c>int</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct BranchId(int Value);

/// <summary>Natural key.</summary>
[StronglyTypedId]
public readonly partial record struct TenantId(string Value);

/// <summary>Uses all IDs, as a JSON payload would.</summary>
public sealed record Transfer(AccountId From, CustomerId Customer, BranchId Branch, TenantId Tenant, CustomerId? Approver);
