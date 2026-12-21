using Moderato.Results;

namespace Catalog.Domain.Shared.Performances.Errors;

/// <summary>A price names a zone the performance's hall does not have.</summary>
/// <param name="ZoneName">The zone named.</param>
public sealed record UnknownZoneError(string ZoneName) : InvalidReferenceError("performances.zone-unknown");
