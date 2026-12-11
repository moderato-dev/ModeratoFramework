using Moderato.Results;

namespace Catalog.Domain.Shared.Performances;

/// <summary>A price names a zone the performance's hall does not have (422).</summary>
/// <param name="ZoneName">The zone named.</param>
public sealed record UnknownZoneError(string ZoneName) : DomainError("performances.zone-unknown");
