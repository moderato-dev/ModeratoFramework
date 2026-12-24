using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Orders;

/// <summary>
/// An order as Payments sees it (<see cref="IPayableOrders"/>): payable while <see cref="OrderState.AwaitingPayment"/>
/// and before <paramref name="ExpiresAt"/>.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="AmountInCents">The total to pay.</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="State">The order's state.</param>
/// <param name="ExpiresAt">When the hold lapses, UTC.</param>
/// <param name="CustomerId">The order's customer (user ID): who may see its payment.</param>
public sealed record PayableOrder(
    OrderId OrderId,
    int AmountInCents,
    string Currency,
    OrderState State,
    DateTimeOffset ExpiresAt,
    string CustomerId
);
