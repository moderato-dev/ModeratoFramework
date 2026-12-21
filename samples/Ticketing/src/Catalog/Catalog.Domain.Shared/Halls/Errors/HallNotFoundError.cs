using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>No such hall for the caller: another tenant's hall does not exist either.</summary>
/// <param name="HallId">The hall asked for.</param>
public sealed record HallNotFoundError(HallId HallId) : NotFoundError("halls.not-found");
