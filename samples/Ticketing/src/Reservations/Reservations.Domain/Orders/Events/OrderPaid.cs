using Moderato.Domain;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders.Events;

/// <summary>The order was paid: its seats are sold.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="AmountInCents">The amount paid.</param>
/// <param name="Currency">The currency.</param>
/// <param name="Seats">The seats sold.</param>
/// <param name="PaidAt">When.</param>
public sealed record OrderPaid(
    OrderId OrderId,
    PerformanceId PerformanceId,
    Guid PaymentId,
    int AmountInCents,
    string Currency,
    IReadOnlyList<string> Seats,
    DateTimeOffset PaidAt)
    : IDomainEvent;
