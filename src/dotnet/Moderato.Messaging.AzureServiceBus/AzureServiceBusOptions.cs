using System.ComponentModel.DataAnnotations;
using Azure.Core;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Settings of the Azure Service Bus transport, section <see cref="SectionName"/>; validated on start. Connect with
/// exactly one of <see cref="ConnectionStringName"/> (emulator, dev) or <see cref="FullyQualifiedNamespace"/> + a
/// <see cref="TokenCredential"/> (managed identity; the default in Azure).
/// </summary>
public sealed class AzureServiceBusOptions : IValidatableObject
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Messaging:AzureServiceBus";

    /// <summary>
    /// The name of the connection string (<c>ConnectionStrings:&lt;name&gt;</c>, user secrets or environment): emulator
    /// and dev only.
    /// </summary>
    public string? ConnectionStringName { get; set; }

    /// <summary>
    /// The namespace (<c>sbns-shop-prd-weu-001.servicebus.windows.net</c>), reached with <see cref="Credential"/> or
    /// the host's <see cref="TokenCredential"/>.
    /// </summary>
    public string? FullyQualifiedNamespace { get; set; }

    /// <summary>
    /// The credential for <see cref="FullyQualifiedNamespace"/>; unset = the <see cref="TokenCredential"/> registered
    /// in the host. Code only.
    /// </summary>
    public TokenCredential? Credential { get; set; }

    /// <summary>
    /// The connection string for provisioning, when it differs from <see cref="ConnectionStringName"/>: the emulator
    /// serves management on another port (<c>Endpoint=sb://localhost:5300;…</c>).
    /// </summary>
    public string? AdministrationConnectionStringName { get; set; }

    /// <summary>
    /// Creates missing topics, subscriptions and rules on start through the administration client. Dev and emulator
    /// only: in Azure, Bicep declares the entities (<see cref="ServiceBusTopology.ToJson"/>) and the app has no Manage
    /// right.
    /// </summary>
    public bool IsProvisioningEnabled { get; set; }

    /// <summary>
    /// Whether the host runs a session processor per subscription of its modules (default). Off: the host only sends,
    /// e.g. a web host whose worker host handles the subscriptions of the same modules.
    /// </summary>
    public bool IsReceivingEnabled { get; set; } = true;

    /// <summary>
    /// The entity settings (max delivery count, lock duration, duplicate detection window, time to live).
    /// </summary>
    [ValidateObjectMembers]
    public ServiceBusTopologySettings Topology { get; set; } = new();

    /// <summary>
    /// Sessions (partition keys) handled at the same time per subscription; within a session one message at a time, in
    /// order.
    /// </summary>
    [Range(1, 1000)]
    public int MaxConcurrentSessions { get; set; } = 8;

    /// <summary>Messages fetched ahead per session receiver; 0 = none (no locks expire while waiting).</summary>
    [Range(0, 1000)]
    public int PrefetchCount { get; set; }

    /// <summary>
    /// How long a session receiver waits for the next message of its key before it takes another session.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:10:00")]
    public TimeSpan SessionIdleTimeout { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>How long the processor keeps renewing the session lock while a handler (or its backoff) runs.</summary>
    [Range(typeof(TimeSpan), "00:00:10", "1.00:00:00")]
    public TimeSpan MaxAutoLockRenewalDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The wait before a message whose handler threw is abandoned, after the first delivery; doubles per delivery.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00", "01:00:00")]
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The longest wait before abandoning; shorter than <see cref="MaxAutoLockRenewalDuration"/> (the lock is held
    /// meanwhile).
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00", "01:00:00")]
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(1);

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(ConnectionStringName) == string.IsNullOrWhiteSpace(FullyQualifiedNamespace))
        {
            yield return new ValidationResult(
                $"Set exactly one of {nameof(ConnectionStringName)} (emulator, dev) or "
                + $"{nameof(FullyQualifiedNamespace)} (managed identity).",
                [nameof(ConnectionStringName), nameof(FullyQualifiedNamespace)]);
        }

        if (RetryMaxDelay < RetryBaseDelay)
        {
            yield return new ValidationResult(
                $"{nameof(RetryMaxDelay)} ({RetryMaxDelay}) must not be shorter than {nameof(RetryBaseDelay)} "
                + $"({RetryBaseDelay}).",
                [nameof(RetryMaxDelay)]);
        }

        if (RetryMaxDelay >= MaxAutoLockRenewalDuration)
        {
            yield return new ValidationResult(
                $"{nameof(RetryMaxDelay)} ({RetryMaxDelay}) must be shorter than {nameof(MaxAutoLockRenewalDuration)} "
                + $"({MaxAutoLockRenewalDuration}): the session lock is held during the wait.",
                [nameof(RetryMaxDelay)]);
        }
    }
}

/// <summary>
/// Data annotations of <see cref="AzureServiceBusOptions"/>, checked by generated code (no reflection).
/// </summary>
[OptionsValidator]
internal sealed partial class AzureServiceBusOptionsValidator : IValidateOptions<AzureServiceBusOptions>;
