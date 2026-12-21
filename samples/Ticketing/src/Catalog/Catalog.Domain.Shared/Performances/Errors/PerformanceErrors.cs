using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>The errors of a performance.</summary>
public static partial class PerformanceErrors
{
    /// <summary>The price list names a zone × ticket type twice.</summary>
    /// <param name="ZoneName">The zone.</param>
    /// <param name="TicketType">The ticket type.</param>
    public sealed record DuplicatePrice(string ZoneName, TicketType TicketType) : InvalidError(
        "performances.price-duplicate");

    /// <summary>The performance does not end after it starts.</summary>
    public sealed record InvalidTimes() : InvalidError("performances.times-invalid");

    /// <summary>The title is not valid.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record InvalidTitle(PerformanceTitleProblem Reason) : InvalidError("performances.title-invalid");

    /// <summary>The performance is cancelled or completed: nothing about it changes any more.</summary>
    /// <param name="State">The performance's state.</param>
    public sealed record Closed(PerformanceState State) : StateConflictError("performances.closed");

    /// <summary>Only a draft can do this (go on sale, change its price list or times).</summary>
    /// <param name="State">The performance's state.</param>
    public sealed record NotDraft(PerformanceState State) : StateConflictError("performances.not-draft");

    /// <summary>The performance has not ended yet, so it cannot be completed.</summary>
    public sealed record NotEnded() : RuleViolationError("performances.not-ended");

    /// <summary>No such performance for the caller: another tenant's performance does not exist either.</summary>
    /// <param name="PerformanceId">The performance asked for.</param>
    public sealed record NotFound(PerformanceId PerformanceId) : NotFoundError("performances.not-found");

    /// <summary>Only a performance on sale can be completed.</summary>
    /// <param name="State">The performance's state.</param>
    public sealed record NotOnSale(PerformanceState State) : StateConflictError("performances.not-on-sale");

    /// <summary>
    /// Another performance in the hall is too close: they overlap, or leave less than the turnaround between them.
    /// </summary>
    /// <param name="OtherPerformanceId">The performance in the way.</param>
    /// <param name="TurnaroundMinutes">The minutes the hall needs between two performances.</param>
    public sealed record Overlaps(PerformanceId OtherPerformanceId, int TurnaroundMinutes) : RuleViolationError(
        "performances.overlaps");

    /// <summary>
    /// The performance has started (or would start in the past): it can no longer be scheduled there, put on sale or
    /// cancelled.
    /// </summary>
    public sealed record StartNotInFuture() : RuleViolationError("performances.start-not-in-future");

    /// <summary>
    /// The price list lacks a price for some zone × ticket type, so the performance cannot go on sale.
    /// </summary>
    /// <param name="Missing">Combinations without a price.</param>
    /// <param name="Required">Combinations the hall needs: zones × ticket types.</param>
    public sealed record PriceListIncomplete(int Missing, int Required) : RuleViolationError(
        "performances.price-list-incomplete");

    /// <summary>A price names a zone the performance's hall does not have.</summary>
    /// <param name="ZoneName">The zone named.</param>
    public sealed record UnknownZone(string ZoneName) : InvalidReferenceError("performances.zone-unknown");
}
