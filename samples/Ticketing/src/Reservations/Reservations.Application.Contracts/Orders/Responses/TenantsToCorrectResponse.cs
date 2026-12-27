namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>What a lower limit of the platform means for the tenants.</summary>
public sealed record TenantsToCorrectResponse
{
    /// <summary>How many tenants have a value above the limit.</summary>
    /// <example>3</example>
    public required int Tenants { get; init; }
}
