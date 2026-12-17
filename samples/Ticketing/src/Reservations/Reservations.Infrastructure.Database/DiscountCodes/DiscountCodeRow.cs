using System.Text.Json;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Infrastructure.Database.DiscountCodes;

/// <summary>Storage row of a discount code (<c>reservations.DiscountCodes</c>); the redeeming orders are JSON, their count a column.</summary>
internal sealed class DiscountCodeRow
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public DiscountCodeId Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public int Percentage { get; set; }

    public DateTimeOffset ValidFrom { get; set; }

    public DateTimeOffset ValidUntil { get; set; }

    public int MaxRedemptions { get; set; }

    public PerformanceId? PerformanceId { get; set; }

    public bool IsActive { get; set; }

    public string Redemptions { get; set; } = "[]";

    public int RedemptionCount { get; set; }

    public long Version { get; set; }

    public DiscountCode ToDomain() => DiscountCode.FromStorage(
        Id, Code, Percentage, ValidFrom, ValidUntil, MaxRedemptions, PerformanceId, IsActive,
        (JsonSerializer.Deserialize<List<Guid>>(Redemptions, Options) ?? []).Select(orderId => new OrderId(orderId)),
        Version);

    public void ApplyFrom(DiscountCode discountCode)
    {
        Code = discountCode.Code;
        Percentage = discountCode.Percentage;
        ValidFrom = discountCode.ValidFrom;
        ValidUntil = discountCode.ValidUntil;
        MaxRedemptions = discountCode.MaxRedemptions;
        PerformanceId = discountCode.PerformanceId;
        IsActive = discountCode.IsActive;
        Redemptions = JsonSerializer.Serialize(discountCode.Redemptions.Select(orderId => orderId.Value).Order().ToList(), Options);
        RedemptionCount = discountCode.RedemptionCount;
    }
}
