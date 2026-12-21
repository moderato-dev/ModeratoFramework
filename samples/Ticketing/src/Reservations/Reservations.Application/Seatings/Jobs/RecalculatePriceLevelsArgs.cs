namespace Reservations.Application.Seatings.Jobs;

/// <summary>
/// Arguments of <see cref="RecalculatePriceLevelsJob"/>: none (recurring, per tenant; the tenant is in the context).
/// </summary>
public sealed record RecalculatePriceLevelsArgs;
