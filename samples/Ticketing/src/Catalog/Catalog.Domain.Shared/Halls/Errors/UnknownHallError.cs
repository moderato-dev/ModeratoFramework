using Moderato.Results;

namespace Catalog.Domain.Shared.Halls.Errors;

/// <summary>The hall a request names does not exist for the caller (another tenant's hall does not exist either).</summary>
/// <param name="HallId">The hall named.</param>
public sealed record UnknownHallError(HallId HallId) : InvalidReferenceError("halls.unknown");
