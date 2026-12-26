using System.ComponentModel.DataAnnotations;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// The entity settings of the topology, the same for every topic and subscription. Fixed by design (not settings):
/// sessions on every subscription (ordering per partition key), duplicate detection on every topic, dead-lettering on
/// expiry.
/// </summary>
public sealed class ServiceBusTopologySettings
{
    /// <summary>Deliveries before the broker dead-letters a message whose handler keeps throwing.</summary>
    [Range(1, 2000)]
    public int MaxDeliveryCount { get; set; } = 10;

    /// <summary>The session lock of a subscription; the processor renews it while a handler runs.</summary>
    [Range(typeof(TimeSpan), "00:00:05", "00:05:00")]
    public TimeSpan LockDuration { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long a topic remembers message IDs: a resend within it (relay crash after send, before mark) is dropped by
    /// the broker. The inbox catches what arrives later.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:20", "7.00:00:00")]
    public TimeSpan DuplicateDetectionWindow { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>How long an unconsumed message lives; then it is dead-lettered, never dropped.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "3650.00:00:00")]
    public TimeSpan MessageTimeToLive { get; set; } = TimeSpan.FromDays(14);
}
