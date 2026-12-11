using Moderato.Results;

namespace Catalog.Domain.Shared.Halls;

/// <summary>No such hall for the caller (404; another tenant's hall does not exist either).</summary>
/// <param name="HallId">The hall asked for.</param>
public sealed record HallNotFoundError(HallId HallId) : DomainError("halls.not-found");
