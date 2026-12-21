using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>The hall's layout cannot change while performances are still to come in it.</summary>
/// <param name="Count">The performances that are not over and not cancelled.</param>
public sealed record HallHasFuturePerformancesError(int Count) : StateConflictError("halls.has-future-performances");
