namespace Moderato.StronglyTypedValues.Tests.Fixtures;

/// <summary>Default: <c>long</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

/// <summary>
/// Guid v7: the ID is needed before saving and travels to other systems; the generator adds <c>New(TimeProvider)</c>.
/// </summary>
[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct AccountId(Guid Value)
{
    /// <summary>Gets an ID no account has: written by the author, kept by the generator.</summary>
    public static AccountId None { get; } = new(Guid.Empty);
}

/// <summary>Guid in SQL Server order: the clustered primary key of a table.</summary>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct LedgerEntryId(Guid Value);

/// <summary>Random Guid: reveals nothing about when it was made.</summary>
[StronglyTypedId(GuidKind.V4)]
public readonly partial record struct SessionId(Guid Value);

/// <summary><c>int</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct BranchId(int Value);

/// <summary>Natural key.</summary>
[StronglyTypedId]
public readonly partial record struct TenantId(string Value);

/// <summary>Uses all IDs, as a JSON payload would.</summary>
public sealed record Transfer(
    AccountId From,
    CustomerId Customer,
    BranchId Branch,
    TenantId Tenant,
    CustomerId? Approver
);
