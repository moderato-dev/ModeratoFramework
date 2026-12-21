using Moderato.Jobs.Abstractions;
using Reservations.Domain.Seatings;

namespace Reservations.Application.Seatings.Jobs;

public sealed class RecalculatePriceLevelsJob(
    ISeatingRepository seatings,
    TimeProvider time
) : IJob<RecalculatePriceLevelsArgs>
{
    public static string Name => "reservations.recalculate-price-levels";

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
