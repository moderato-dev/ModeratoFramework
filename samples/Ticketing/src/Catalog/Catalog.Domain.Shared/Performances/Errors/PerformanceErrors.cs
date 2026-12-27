using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

public static partial class PerformanceErrors
{
    public sealed record DuplicatePrice(string ZoneName, TicketType TicketType) : InvalidError(
        "performances.price-duplicate");

    public sealed record InvalidPrice(PriceProblem Reason) : InvalidError("performances.price-invalid");
    public sealed record InvalidTimes() : InvalidError("performances.times-invalid");
    public sealed record InvalidTitle(PerformanceTitleProblem Reason) : InvalidError("performances.title-invalid");
    public sealed record Closed(PerformanceState State) : StateConflictError("performances.closed");
    public sealed record NotDraft(PerformanceState State) : StateConflictError("performances.not-draft");
    public sealed record NotEnded() : RuleViolationError("performances.not-ended");
    public sealed record NotFound(PerformanceId PerformanceId) : NotFoundError("performances.not-found");
    public sealed record NotOnSale(PerformanceState State) : StateConflictError("performances.not-on-sale");

    public sealed record Overlaps(PerformanceId OtherPerformanceId, int TurnaroundMinutes) : RuleViolationError(
        "performances.overlaps");

    public sealed record StartNotInFuture() : RuleViolationError("performances.start-not-in-future");

    public sealed record PriceListIncomplete(int Missing, int Required) : RuleViolationError(
        "performances.price-list-incomplete");

    public sealed record UnknownZone(string ZoneName) : InvalidReferenceError("performances.zone-unknown");
}
