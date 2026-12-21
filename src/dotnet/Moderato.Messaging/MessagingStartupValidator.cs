using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// Checks on start what DI cannot: one transport, an outbox store per publishing module, an inbox store per subscribing
/// module, a job scheduler and the registered job for every timeout.
/// </summary>
internal sealed class MessagingStartupValidator(
    IServiceProvider services,
    MessagingRegistry registry
)
{
    public void Validate()
    {
        _ = services.GetService<IMessageTransport>() ?? throw OutboxRelay.NoTransport();

        var keyed = services.GetRequiredService<IServiceProviderIsKeyedService>();
        foreach (var module in registry.PublishingModules)
        {
            if (!keyed.IsKeyedService(typeof(IOutboxStore), module))
            {
                throw new InvalidOperationException(
                    $"Module '{module}' publishes messages but has no {nameof(IOutboxStore)} keyed \"{module}\": add "
                    + "the EF Core outbox, or m.UseInMemoryStores() in tests.");
            }
        }

        foreach (var module in registry.SubscribingModules)
        {
            if (!keyed.IsKeyedService(typeof(IInboxStore), module))
            {
                throw new InvalidOperationException(
                    $"Module '{module}' subscribes to messages but has no {nameof(IInboxStore)} keyed \"{module}\": "
                    + "add the EF Core outbox, or m.UseInMemoryStores() in tests.");
            }
        }

        // A send-only host (receiving disabled, ADR-0044) never runs the timeout subscriptions, so it needs no jobs
        // runtime.
        if (services.GetService<MessageReceiving>() is { IsEnabled: false })
        {
            return;
        }

        ValidateTimeouts();
    }

    private void ValidateTimeouts()
    {
        var timeouts = registry.Timeouts.ToList();
        if (timeouts.Count == 0)
        {
            return;
        }

        if (!services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IJobScheduler)))
        {
            throw new InvalidOperationException(
                $"Timeout subscription '{timeouts[0].Subscription.Name}' schedules a job but no "
                + $"{nameof(IJobScheduler)} is registered: add the jobs runtime (AddModeratoJobs and an adapter).");
        }

        var jobRegistry = services.GetService<IJobRegistry>() ?? throw new InvalidOperationException(
            $"Timeout subscription '{timeouts[0].Subscription.Name}' schedules a job and an {nameof(IJobScheduler)} is "
            + $"registered, but no {nameof(IJobRegistry)}: add the jobs runtime (AddModeratoJobs and an adapter).");
        var jobNames = jobRegistry.JobNames;
        foreach (var (subscription, jobName) in timeouts)
        {
            if (!jobNames.Contains(jobName))
            {
                throw new InvalidOperationException(
                    $"Timeout subscription '{subscription.Name}' schedules job '{jobName}', which is not registered: "
                    + "add it to the module's AddJobs(..., jobs => jobs.AddJob<T>()).");
            }
        }
    }
}
