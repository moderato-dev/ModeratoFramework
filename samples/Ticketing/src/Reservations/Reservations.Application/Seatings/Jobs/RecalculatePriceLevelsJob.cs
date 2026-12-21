using Moderato.Jobs.Abstractions;
using Reservations.Domain.Seatings;

namespace Reservations.Application.Seatings.Jobs;

/// <summary>
/// Every 5 minutes, per tenant: the price level of every performance still selling follows its occupancy and the time
/// until the start. New holds get the new prices; existing orders keep theirs. A seating changed meanwhile (a hold) is
/// left for the next run.
/// </summary>
/// <param name="seatings">The seatings.</param>
/// <param name="time">The clock.</param>
public sealed class RecalculatePriceLevelsJob(
    ISeatingRepository seatings,
    TimeProvider time
) : IJob<RecalculatePriceLevelsArgs>
{
    /// <summary>The job name (and recurring ID).</summary>
    public static string Name => "reservations.recalculate-price-levels";

    /// <inheritdoc />
    public async Task<JobOutcome> ExecuteAsync(
        RecalculatePriceLevelsArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        foreach (var performanceId in await seatings.ListSellingAsync(time.GetUtcNow(), cancellationToken))
        {
            var seating = await seatings.GetAsync(performanceId, cancellationToken);
            if (seating is null || !seating.RecalculatePriceLevel(time))
                continue;

            var saved = await seatings.SaveAsync(seating, cancellationToken);
            if (saved.IsFailure)
                continue;   // changed by a hold meanwhile: the next run recalculates it
        }

        return JobOutcome.Succeeded;
    }
}
