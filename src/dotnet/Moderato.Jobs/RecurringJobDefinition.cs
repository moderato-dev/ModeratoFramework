using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>A recurring job as an adapter stores it: strings only.</summary>
/// <param name="Id">The recurring job ID (<c>reservations.recalculate-price-levels</c>).</param>
/// <param name="JobName">The job every occurrence enqueues.</param>
/// <param name="ArgsJson">The arguments as JSON.</param>
/// <param name="Cron">The 5-field cron expression (<see cref="JobSchedule.Expression"/>).</param>
/// <param name="TimeZoneId">The IANA time zone the expression is evaluated in.</param>
/// <param name="Scope">Host or per tenant.</param>
public sealed record RecurringJobDefinition(
    string Id,
    string JobName,
    string ArgsJson,
    string Cron,
    string TimeZoneId,
    RecurringScope Scope
)
{
    /// <summary>The user who added or changed it while the app ran (<see cref="IRecurringJobs"/>): the audit shows its
    /// occurrences as triggered by this user. <see langword="null"/> for a declared one.</summary>
    public string? TriggeredByUserId { get; init; }

    /// <summary>The first occurrence strictly after <paramref name="after"/>, daylight saving time included (see
    /// <see cref="JobSchedule"/>).</summary>
    /// <param name="after">The instant to start from.</param>
    /// <returns>The occurrence, with the time zone's offset.</returns>
    public DateTimeOffset GetNextOccurrence(DateTimeOffset after) =>
        JobSchedule.Cron(Cron).GetNextOccurrence(after, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));
}
