using Moderato.Results;

namespace Catalog.Domain.Shared.Halls;

/// <summary>The hall's layout cannot change while performances are still to come in it (422).</summary>
/// <param name="Count">The performances that are not over and not cancelled.</param>
public sealed record HallHasFuturePerformancesError(int Count) : DomainError("halls.has-future-performances");
