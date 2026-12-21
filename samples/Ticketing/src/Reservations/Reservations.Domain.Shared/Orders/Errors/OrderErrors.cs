using Moderato.Results;

namespace Reservations.Domain.Shared.Orders.Errors;

public static partial class OrderErrors
{
    public sealed record HoldExpired(DateTimeOffset ExpiredAt) : StateConflictError("orders.hold-expired");
    public sealed record InvalidBuyer(BuyerProblem Reason) : InvalidError("orders.buyer-invalid");
    public sealed record NotCancellable(OrderState State) : StateConflictError("orders.not-cancellable");
    public sealed record NotFound(OrderId OrderId) : NotFoundError("orders.not-found");
    public sealed record NotPending(OrderState State) : StateConflictError("orders.not-pending");
}
