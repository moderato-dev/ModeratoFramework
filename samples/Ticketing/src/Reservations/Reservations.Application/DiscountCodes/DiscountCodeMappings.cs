using System.Linq.Expressions;
using Moderato.Contracts;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.DiscountCodes;

public static class DiscountCodeMappings
{
    public static readonly Expression<Func<DiscountCode, DiscountCodeListItem>> ToListItem =
        d => new DiscountCodeListItem
        {
            DiscountCodeId = d.Id,
            Code = d.Code,
            Percentage = d.Percentage,
            ValidFrom = d.ValidFrom,
            ValidUntil = d.ValidUntil,
            MaxRedemptions = d.MaxRedemptions,
            Redemptions = d.RedemptionCount,
            PerformanceId = d.PerformanceId,
            IsActive = d.IsActive,
        };

    public static PagedResult<DiscountCodeListItem> WithTitles(
        this PagedResult<DiscountCodeListItem> page,
        IReadOnlyDictionary<PerformanceId, string> titles) =>
        new([.. page.Items.Select(c => c.WithTitle(titles))], page.Page, page.PageSize, page.TotalItems);

    private static DiscountCodeListItem WithTitle(
        this DiscountCodeListItem code,
        IReadOnlyDictionary<PerformanceId, string> titles) =>
        code.PerformanceId is { } performanceId
            ? code with { PerformanceTitle = titles.GetValueOrDefault(performanceId) }
            : code;

    public static DiscountCodeResponse ToResponse(
        this DiscountCode code,
        DateTimeOffset now,
        IReadOnlyList<DiscountCodeRedemption> redeemedBy) => new()
    {
        DiscountCodeId = code.Id,
        Code = code.Code,
        Percentage = code.Percentage,
        ValidFrom = code.ValidFrom,
        ValidUntil = code.ValidUntil,
        MaxRedemptions = code.MaxRedemptions,
        Redemptions = code.RedemptionCount,
        RemainingRedemptions = code.RemainingRedemptions,
        PerformanceId = code.PerformanceId,
        Status = code.StatusAt(now),
        RedeemedBy = redeemedBy,
    };
}
