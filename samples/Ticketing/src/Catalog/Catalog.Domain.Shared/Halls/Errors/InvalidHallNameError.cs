using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>The hall name is not valid.</summary>
/// <param name="Reason">Why.</param>
public sealed record InvalidHallNameError(HallNameProblem Reason) : InvalidError("halls.name-invalid");
