using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

public static partial class HallErrors
{
    public sealed record CapacityExceeded(int Actual, int Maximum) : RuleViolationError("halls.capacity-exceeded");
    public sealed record HasFuturePerformances(int Count) : StateConflictError("halls.has-future-performances");
    public sealed record NotFound(HallId HallId) : NotFoundError("halls.not-found");

    public sealed record InvalidLayout(HallLayoutProblem Problem, string Subject) : RuleViolationError(
        "halls.layout-invalid");

    public sealed record InvalidName(HallNameProblem Reason) : InvalidError("halls.name-invalid");
    public sealed record Unknown(HallId HallId) : InvalidReferenceError("halls.unknown");
}
