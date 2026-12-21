using System.Text.RegularExpressions;
using Moderato.Domain;
using Moderato.Results;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.DiscountCodes;

/// <summary>
/// A percentage off an order, valid in a period, at most so many redemptions, optionally for one performance only. A
/// redemption counts when an order is paid with it as its discount, once per order. The maximum is checked when the
/// code is applied, so orders already holding the code when the last redemption counts still get it when paid
/// (documented race, no lock).
/// </summary>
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

    /// <summary>The ID.</summary>
    public DiscountCodeId Id { get; private set; }

    /// <summary>The code customers enter, upper-case.</summary>
    public string Code { get; private set; }

    /// <summary>The percentage off.</summary>
    public int Percentage { get; private set; }

    /// <summary>Valid from (inclusive).</summary>
    public DateTimeOffset ValidFrom { get; private set; }

    /// <summary>Valid until (exclusive).</summary>
    public DateTimeOffset ValidUntil { get; private set; }

    /// <summary>At most this many redemptions.</summary>
    public int MaxRedemptions { get; private set; }

    /// <summary>The only performance it applies to, or <see langword="null"/> for all.</summary>
    public PerformanceId? PerformanceId { get; private set; }

    /// <summary>Whether it can still be applied.</summary>
    public bool IsActive { get; private set; }

    /// <summary>The paid orders that redeemed it.</summary>
    public IReadOnlyCollection<OrderId> Redemptions => _redemptions;

    /// <summary>How often it was redeemed.</summary>
    public int RedemptionCount { get; private set; }

    /// <summary>How many redemptions are left (never below zero: see the documented race).</summary>
    public int RemainingRedemptions => Math.Max(0, MaxRedemptions - RedemptionCount);

    /// <summary>A new, active discount code; the code is trimmed and upper-cased.</summary>
    /// <param name="code">The code.</param>
    /// <param name="percentage">1–100.</param>
    /// <param name="validFrom">Valid from.</param>
    /// <param name="validUntil">Valid until, after <paramref name="validFrom"/>.</param>
    /// <param name="maxRedemptions">1 to the limit.</param>
    /// <param name="performanceId">The only performance, or <see langword="null"/>.</param>
    /// <param name="time">The clock (the ID).</param>
    /// <returns>The code, or what is wrong.</returns>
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

    /// <summary>Rebuilds a stored code without checks.</summary>
    /// <param name="id">ID.</param>
    /// <param name="code">Code.</param>
    /// <param name="percentage">Percentage.</param>
    /// <param name="validFrom">From.</param>
    /// <param name="validUntil">Until.</param>
    /// <param name="maxRedemptions">Maximum.</param>
    /// <param name="performanceId">Performance.</param>
    /// <param name="isActive">Active.</param>
    /// <param name="redemptions">Redeeming orders.</param>
    /// <param name="version">Stored version.</param>
    /// <returns>The code.</returns>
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

    /// <summary>Stops the code from being applied; orders that hold it keep it. Idempotent.</summary>
    public void Deactivate() => IsActive = false;

    /// <summary>
    /// Whether the code applies to an order of <paramref name="performanceId"/> at <paramref name="now"/>.
    /// </summary>
    /// <param name="performanceId">The order's performance.</param>
    /// <param name="now">Now.</param>
    /// <returns>Success, or why not.</returns>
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

    /// <summary>
    /// Where the code stands at <paramref name="now"/>: deactivated first, then its validity, then its redemptions.
    /// </summary>
    /// <param name="now">Now.</param>
    /// <returns>The status.</returns>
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

    /// <summary>Counts the redemption of a paid order; once per order (idempotent).</summary>
    /// <param name="orderId">The paid order.</param>
    /// <returns>Whether it counted now.</returns>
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
