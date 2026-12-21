using Moderato.StronglyTypedValues;

namespace Payments.Domain.Shared.Payments;

/// <summary>
/// A payment's ID: a Guid in SQL Server order (the generator adds <c>New(TimeProvider)</c>), known before the insert
/// (the PSP's idempotency key and the session's reference).
/// </summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct PaymentId(Guid Value);
