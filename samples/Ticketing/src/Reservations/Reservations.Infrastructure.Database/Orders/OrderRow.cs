using System.Text.Json;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.Orders;

/// <summary>Storage row of an order (<c>reservations.Orders</c>); lines and rejected payments are JSON, totals columns for lists.</summary>
internal sealed class OrderRow
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public OrderId Id { get; set; }

    public PerformanceId PerformanceId { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public OrderState State { get; set; }

    public PriceLevel PriceLevel { get; set; }

    public DateTimeOffset PlacedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public string Lines { get; set; } = "[]";

    public int TicketCount { get; set; }

    public int SubtotalInCents { get; set; }

    public int TotalInCents { get; set; }

    public DiscountCodeId? DiscountCodeId { get; set; }

    public string? DiscountCode { get; set; }

    public int? DiscountPercentage { get; set; }

    public string? BuyerEmail { get; set; }

    public string? BuyerName { get; set; }

    public Guid? PaymentId { get; set; }

    public DateTimeOffset? PaidAt { get; set; }

    public CancellationReason? CancellationReason { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public string RejectedPayments { get; set; } = "[]";

    public long Version { get; set; }

    public Order ToDomain() => Order.FromStorage(
        Id, PerformanceId, CustomerId,
        JsonSerializer.Deserialize<List<OrderLine>>(Lines, Options) ?? [],
        PriceLevel, State, PlacedAt, ExpiresAt,
        DiscountCodeId is { } discountCodeId ? new AppliedDiscountCode(discountCodeId, DiscountCode ?? string.Empty, DiscountPercentage ?? 0) : null,
        BuyerEmail is not null && BuyerName is not null ? Buyer.FromStorage(BuyerEmail, BuyerName) : null,
        PaymentId, PaidAt, CancellationReason, ClosedAt,
        JsonSerializer.Deserialize<List<Guid>>(RejectedPayments, Options) ?? [],
        Version);

    public void ApplyFrom(Order order)
    {
        PerformanceId = order.PerformanceId;
        CustomerId = order.CustomerId;
        State = order.State;
        PriceLevel = order.PriceLevel;
        PlacedAt = order.PlacedAt;
        ExpiresAt = order.ExpiresAt;
        Lines = JsonSerializer.Serialize(order.Lines, Options);
        TicketCount = order.Lines.Count;
        SubtotalInCents = order.SubtotalInCents;
        TotalInCents = order.TotalInCents;
        DiscountCodeId = order.DiscountCode?.DiscountCodeId;
        DiscountCode = order.DiscountCode?.Code;
        DiscountPercentage = order.DiscountCode?.Percentage;
        BuyerEmail = order.Buyer?.Email;
        BuyerName = order.Buyer?.Name;
        PaymentId = order.PaymentId;
        PaidAt = order.PaidAt;
        CancellationReason = order.CancellationReason;
        ClosedAt = order.ClosedAt;
        RejectedPayments = JsonSerializer.Serialize(order.RejectedPayments, Options);
    }
}
