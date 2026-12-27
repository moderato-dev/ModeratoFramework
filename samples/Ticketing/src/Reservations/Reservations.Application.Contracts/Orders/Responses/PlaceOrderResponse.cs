using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>The new order.</summary>
public sealed record PlaceOrderResponse
{
    /// <summary>The order's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required OrderId OrderId { get; init; }

    /// <summary>The total (with the group discount, when it applies), in euro cents.</summary>
    /// <example>5000</example>
    public required int TotalInCents { get; init; }

    /// <summary>When the hold lapses, UTC.</summary>
    /// <example>2026-12-11T09:15:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }
}
