using Moderato.Results;

namespace Reservations.Domain.Shared.Orders;

/// <summary>The order's hold has lapsed (422): its seats may be someone else's now.</summary>
/// <param name="ExpiredAt">When the hold lapsed, UTC.</param>
public sealed record HoldExpiredError(DateTimeOffset ExpiredAt) : DomainError("orders.hold-expired");
