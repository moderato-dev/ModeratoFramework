using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.Logging;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Opt-in, dev only: creates the topics, subscriptions and rules of a topology that do not exist yet. Never changes or
/// deletes an existing entity (sessions and duplicate detection cannot change after creation anyway); in Azure, Bicep
/// owns the entities.
/// </summary>
internal sealed partial class ServiceBusTopologyProvisioner(
    ServiceBusAdministrationClient administration,
    ILogger logger
)
{
    public async Task ApplyAsync(ServiceBusTopology topology, CancellationToken cancellationToken)
    {
        var settings = topology.Settings;
        foreach (var topic in topology.Topics)
        {
            if (!await administration.TopicExistsAsync(topic.Name, cancellationToken).ConfigureAwait(false))
            {
                await administration.CreateTopicAsync(
                    new CreateTopicOptions(topic.Name)
                    {
                        RequiresDuplicateDetection = true,
                        DuplicateDetectionHistoryTimeWindow = settings.DuplicateDetectionWindow,
                        DefaultMessageTimeToLive = settings.MessageTimeToLive,
                        SupportOrdering = true,
                    },
                    cancellationToken).ConfigureAwait(false);
                LogCreated("topic", topic.Name);
            }
        }

        foreach (var subscription in topology.Subscriptions)
        {
            if (!await administration.SubscriptionExistsAsync(
                subscription.Topic,
                subscription.Name,
                cancellationToken).ConfigureAwait(false))
            {
                await administration.CreateSubscriptionAsync(
                    new CreateSubscriptionOptions(subscription.Topic, subscription.Name)
                    {
                        RequiresSession = true,
                        MaxDeliveryCount = settings.MaxDeliveryCount,
                        LockDuration = settings.LockDuration,
                        DefaultMessageTimeToLive = settings.MessageTimeToLive,
                        DeadLetteringOnMessageExpiration = true,
                        EnableDeadLetteringOnFilterEvaluationExceptions = true,
                    },
                    new CreateRuleOptions(
                        ServiceBusTopology.RuleName,
                        new CorrelationRuleFilter { Subject = subscription.MessageType }),
                    cancellationToken).ConfigureAwait(false);
                LogCreated("subscription", $"{subscription.Topic}/{subscription.Name}");
            }
        }
    }

    [LoggerMessage(1, LogLevel.Information, "Provisioned Service Bus {Kind} {Name} (IsProvisioningEnabled; dev only)")]
    private partial void LogCreated(string kind, string name);
}
