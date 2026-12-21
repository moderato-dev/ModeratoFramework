using System.Text.RegularExpressions;
using Moderato.Domain;
using Moderato.Results;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.DiscountCodes;

public sealed partial class DiscountCode : AggregateRoot
{
    private List<OrderId> _redemptions = [];

#pragma warning disable CS8618 // EF Core binds this one and sets every mapped member (ADR-0050).
    private DiscountCode()
    {
    }
#pragma warning restore CS8618

    private DiscountCode(
        DiscountCodeId id,
        string code,
        int percentage,
        DateTimeOffset validFrom,
        DateTimeOffset validUntil,
        int maxRedemptions,
        PerformanceId? performanceId,
        bool isActive,
        IEnumerable<OrderId> redemptions,
        long version)
        : base(version)
    {
        Id = id;
        Code = code;
        Percentage = percentage;
        ValidFrom = validFrom;
        ValidUntil = validUntil;
        MaxRedemptions = maxRedemptions;
        PerformanceId = performanceId;
        IsActive = isActive;
        _redemptions = [.. redemptions.Distinct()];
        RedemptionCount = _redemptions.Count;
    }

    public DiscountCodeId Id { get; private set; }

    public string Code { get; private set; }

    public int Percentage { get; private set; }

    public DateTimeOffset ValidFrom { get; private set; }

    public DateTimeOffset ValidUntil { get; private set; }

    public int MaxRedemptions { get; private set; }

    public PerformanceId? PerformanceId { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<OrderId> Redemptions => _redemptions;

    public int RedemptionCount { get; private set; }

    public int RemainingRedemptions => Math.Max(0, MaxRedemptions - RedemptionCount);

    public static Result<DiscountCode, DiscountCodeErrors.Invalid> Create(
        string? code,
        int percentage,
        DateTimeOffset validFrom,
        DateTimeOffset validUntil,
        int maxRedemptions,
        PerformanceId? performanceId,
        TimeProvider time)
    {
        var normalized = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CodeRegex().IsMatch(normalized))
            return new DiscountCodeErrors.Invalid(DiscountCodeDefinitionProblem.CodeInvalid);

        if (percentage is < DiscountCodeConstants.MinPercentage or > DiscountCodeConstants.MaxPercentage)
            return new DiscountCodeErrors.Invalid(DiscountCodeDefinitionProblem.PercentageOutOfRange);

        if (validUntil <= validFrom)
            return new DiscountCodeErrors.Invalid(DiscountCodeDefinitionProblem.ValidityInvalid);

        if (maxRedemptions is < 1 or > DiscountCodeConstants.MaxRedemptionsLimit)
            return new DiscountCodeErrors.Invalid(DiscountCodeDefinitionProblem.MaxRedemptionsOutOfRange);

        return new DiscountCode(
            DiscountCodeId.New(time),
            normalized,
            percentage,
            validFrom,
            validUntil,
            maxRedemptions,
            performanceId,
            isActive: true,
            redemptions: [],
            version: 0);
    }

    public static DiscountCode FromStorage(
        DiscountCodeId id,
        string code,
        int percentage,
        DateTimeOffset validFrom,
        DateTimeOffset validUntil,
        int maxRedemptions,
        PerformanceId? performanceId,
        bool isActive,
        IEnumerable<OrderId> redemptions,
        long version) =>
        new(id, code, percentage, validFrom, validUntil, maxRedemptions, performanceId, isActive, redemptions, version);

    public void Deactivate() => IsActive = false;

    public Result<DiscountCodeErrors.NotApplicable> CheckApplicableTo(PerformanceId performanceId, DateTimeOffset now)
    {
        if (!IsActive)
            return new DiscountCodeErrors.NotApplicable(DiscountCodeProblem.Inactive);

        if (now < ValidFrom)
            return new DiscountCodeErrors.NotApplicable(DiscountCodeProblem.NotYetValid);

        if (now >= ValidUntil)
            return new DiscountCodeErrors.NotApplicable(DiscountCodeProblem.Expired);

        if (RedemptionCount >= MaxRedemptions)
            return new DiscountCodeErrors.NotApplicable(DiscountCodeProblem.Exhausted);

        if (PerformanceId is { } only && only != performanceId)
            return new DiscountCodeErrors.NotApplicable(DiscountCodeProblem.OtherPerformance);

        return Result.Ok();
    }

    public DiscountCodeStatus StatusAt(DateTimeOffset now)
    {
        if (!IsActive)
            return DiscountCodeStatus.Deactivated;

        if (now >= ValidUntil)
            return DiscountCodeStatus.Expired;

        if (now < ValidFrom)
            return DiscountCodeStatus.Scheduled;

        return RemainingRedemptions == 0 ? DiscountCodeStatus.Exhausted : DiscountCodeStatus.Active;
    }

    public bool Redeem(OrderId orderId)
    {
        if (_redemptions.Contains(orderId))
            return false;

        _redemptions.Add(orderId);
        RedemptionCount = _redemptions.Count;
        return true;
    }

    [GeneratedRegex(DiscountCodeConstants.CodePattern)]
    private static partial Regex CodeRegex();
}
