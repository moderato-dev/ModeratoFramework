using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Queries;

/// <summary>A page of orders (HTTP <c>QUERY</c>), newest first (then ID); every filter is optional.</summary>
public sealed record FindOrdersQuery : PageRequest, IQuery<PagedResult<OrderListItem>>
{
    /// <summary>Only this performance.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public PerformanceId? PerformanceId { get; init; }

    /// <summary>Only this state.</summary>
    /// <example>AwaitingPayment</example>
    public OrderState? State { get; init; }

    /// <summary>Only this customer's orders (user ID).</summary>
    /// <example>customer-1</example>
    [MaxLength(OrderConstants.CustomerIdMaxLength)]
    public string? CustomerId { get; init; }

    /// <summary>Only orders placed at or after this time.</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    public DateTimeOffset? PlacedFrom { get; init; }

    /// <summary>Only orders placed before this time.</summary>
    /// <example>2027-01-01T00:00:00+00:00</example>
    public DateTimeOffset? PlacedBefore { get; init; }
}
