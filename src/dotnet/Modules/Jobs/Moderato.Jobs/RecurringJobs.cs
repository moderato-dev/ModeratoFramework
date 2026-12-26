using Moderato.Context;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

internal sealed class RecurringJobs(
    JobRegistry registry,
    JobSerializer serializer,
    IRecurringJobBackend backend,
    ICurrentUser? user
) : IRecurringJobs
{
    public Task AddOrUpdateAsync<TArgs>(
        string id,
        TArgs args,
        JobSchedule schedule,
        string ianaTimeZone,
        RecurringScope scope,
        CancellationToken cancellationToken)
        where TArgs : notnull
    {
        JobNames.EnsureValid(id, nameof(id));
        ArgumentNullException.ThrowIfNull(args);
        if (schedule == default)
        {
            throw new ArgumentException("Use JobSchedule.Cron or JobSchedule.Every.", nameof(schedule));
        }

        JobTimeZones.Find(ianaTimeZone, nameof(ianaTimeZone));
        var registration = registry.GetByArgs(typeof(TArgs));
        var definition = new RecurringJobDefinition(
            id,
            registration.Name,
            serializer.Serialize(args),
            schedule.Expression,
            ianaTimeZone,
            scope)
        {
            TriggeredByUserId = user?.UserId ?? user?.TriggeredByUserId,
        };
        return backend.AddOrUpdateAsync(definition, cancellationToken);
    }

    public Task RemoveAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return backend.RemoveAsync(id, cancellationToken);
    }
}
