using Moderato.Results;

namespace Catalog.Domain.Shared.Halls;

/// <summary>The layout has more seats than a hall holds (422).</summary>
/// <param name="Actual">The seats in the layout.</param>
/// <param name="Maximum">The most seats a hall holds.</param>
public sealed record HallCapacityExceededError(int Actual, int Maximum) : DomainError("halls.capacity-exceeded");
