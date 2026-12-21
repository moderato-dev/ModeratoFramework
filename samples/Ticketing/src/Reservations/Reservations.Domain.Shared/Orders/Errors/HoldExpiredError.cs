using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>The order's hold has lapsed: its seats may be someone else's now.</summary>
/// <param name="ExpiredAt">When the hold lapsed, UTC.</param>
public sealed record HoldExpiredError(DateTimeOffset ExpiredAt) : StateConflictError("orders.hold-expired");
