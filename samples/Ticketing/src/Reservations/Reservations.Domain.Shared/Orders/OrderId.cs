using Moderato.StronglyTypedValues;

namespace Reservations.Domain.Shared.Orders;

/// <summary>
/// An order's ID: a Guid in SQL Server order (the generator adds <c>New(TimeProvider)</c>), known before the insert
/// (the seats are held for it, and the <c>Location</c> and an idempotent replay need it).
/// </summary>
/// <param name="Value">The Guid.</param>
[StronglyTypedId(GuidKind.SqlServerSequential)]
public readonly partial record struct OrderId(Guid Value);
