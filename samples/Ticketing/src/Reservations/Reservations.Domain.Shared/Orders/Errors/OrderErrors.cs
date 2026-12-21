using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

/// <summary>The errors of an order.</summary>
public static partial class OrderErrors
{
    /// <summary>The order's hold has lapsed: its seats may be someone else's now.</summary>
    /// <param name="ExpiredAt">When the hold lapsed, UTC.</param>
    public sealed record HoldExpired(DateTimeOffset ExpiredAt) : StateConflictError("orders.hold-expired");

    /// <summary>The buyer's details are not valid.</summary>
    /// <param name="Reason">What is wrong.</param>
    public sealed record InvalidBuyer(BuyerProblem Reason) : InvalidError("orders.buyer-invalid");

    /// <summary>The order cannot be cancelled in its state: paid, expired or refunded.</summary>
    /// <param name="State">The order's state.</param>
    public sealed record NotCancellable(OrderState State) : StateConflictError("orders.not-cancellable");

    /// <summary>No such order for the caller: another customer's or tenant's order does not exist either.</summary>
    /// <param name="OrderId">The order asked for.</param>
    public sealed record NotFound(OrderId OrderId) : NotFoundError("orders.not-found");

    /// <summary>Only a pending order changes its discount or checks out.</summary>
    /// <param name="State">The order's state.</param>
    public sealed record NotPending(OrderState State) : StateConflictError("orders.not-pending");
}
