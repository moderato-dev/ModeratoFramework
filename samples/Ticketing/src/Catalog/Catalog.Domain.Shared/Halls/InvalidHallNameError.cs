using Moderato.Results;

namespace Catalog.Domain.Shared.Halls;

/// <summary>The hall name is not valid (400 on <c>Name</c>).</summary>
/// <param name="Reason">Why.</param>
public sealed record InvalidHallNameError(HallNameProblem Reason) : DomainError("halls.name-invalid");
