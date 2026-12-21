using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>The errors of a hall.</summary>
public static partial class HallErrors
{
    /// <summary>The layout has more seats than a hall holds.</summary>
    /// <param name="Actual">The seats in the layout.</param>
    /// <param name="Maximum">The most seats a hall holds.</param>
    public sealed record CapacityExceeded(int Actual, int Maximum) : RuleViolationError("halls.capacity-exceeded");

    /// <summary>The hall's layout cannot change while performances are still to come in it.</summary>
    /// <param name="Count">The performances that are not over and not cancelled.</param>
    public sealed record HasFuturePerformances(int Count) : StateConflictError("halls.has-future-performances");

    /// <summary>No such hall for the caller: another tenant's hall does not exist either.</summary>
    /// <param name="HallId">The hall asked for.</param>
    public sealed record NotFound(HallId HallId) : NotFoundError("halls.not-found");

    /// <summary>The hall layout breaks a rule of its shape.</summary>
    /// <param name="Problem">Which rule.</param>
    /// <param name="Subject">The zone name, row label or seat label concerned; empty when none.</param>
    public sealed record InvalidLayout(HallLayoutProblem Problem, string Subject) : RuleViolationError(
        "halls.layout-invalid");

    /// <summary>The hall name is not valid.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record InvalidName(HallNameProblem Reason) : InvalidError("halls.name-invalid");

    /// <summary>
    /// The hall a request names does not exist for the caller (another tenant's hall does not exist either).
    /// </summary>
    /// <param name="HallId">The hall named.</param>
    public sealed record Unknown(HallId HallId) : InvalidReferenceError("halls.unknown");
}
