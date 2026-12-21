using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>The layout has more seats than a hall holds.</summary>
/// <param name="Actual">The seats in the layout.</param>
/// <param name="Maximum">The most seats a hall holds.</param>
public sealed record HallCapacityExceededError(int Actual, int Maximum) : RuleViolationError("halls.capacity-exceeded");
