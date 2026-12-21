using Moderato.StronglyTypedValues;

namespace Reservations.Domain.Shared.DiscountCodes;

/// <summary>
/// A discount code's ID: a Guid in SQL Server order (the generator adds <c>New(TimeProvider)</c>), known before the
/// insert (the <c>Location</c> and an idempotent replay need it).
/// </summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct DiscountCodeId(Guid Value);
