namespace Catalog.Application.Contracts.Venues.Responses;

/// <summary>What the caller may do with the venue of the address.</summary>
public sealed record VenueAccessResponse
{
    /// <summary>Whether the caller manages this venue: by a role on it or on the whole organisation.</summary>
    /// <example>true</example>
    public required bool CanManage { get; init; }
}
