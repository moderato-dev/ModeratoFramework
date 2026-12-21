using System.ComponentModel.DataAnnotations;

namespace Moderato.Messaging;

/// <summary>
/// Settings of the outbox relay, section <see cref="SectionName"/>; validated on start. Retry delay after failed
/// attempt <c>n</c>: <c>min(RetryMaxDelay, RetryBaseDelay × RetryBackoffFactor^(n-1)) × (1 − RetryJitterRatio ×
/// random)</c>.
/// </summary>
public sealed class OutboxRelayOptions : IValidatableObject
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Messaging:Relay";

    /// <summary>
    /// Runs the background relay in this host. Off: only <see cref="OutboxRelay.RelayOnceAsync"/> relays (tests, a host
    /// that must not send).
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Messages leased and sent per module per pass.</summary>
    [Range(1, 10_000)]
    public int BatchSize { get; set; } = 100;

    /// <summary>The safety-net poll; a commit in this process nudges the relay at once.</summary>
    [Range(typeof(TimeSpan), "00:00:00.010", "01:00:00")]
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long a leased batch is invisible to other relays; must exceed a normal send.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>The delay after the first failed attempt.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "1.00:00:00")]
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>The growth of the delay per failed attempt.</summary>
    [Range(1.0, 10.0)]
    public double RetryBackoffFactor { get; set; } = 2;

    /// <summary>The longest delay between attempts.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "7.00:00:00")]
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Up to this share of the delay is taken off at random, so failed messages do not retry in lockstep.
    /// </summary>
    [Range(0.0, 1.0)]
    public double RetryJitterRatio { get; set; } = 0.2;

    /// <summary>
    /// Attempts (the first included) before a message is dead-lettered. With the other defaults that is about 1.5 to 2
    /// hours of retries.
    /// </summary>
    [Range(1, 1000)]
    public int MaxAttempts { get; set; } = 20;

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (RetryMaxDelay < RetryBaseDelay)
        {
            yield return new ValidationResult(
                $"{nameof(RetryMaxDelay)} ({RetryMaxDelay}) must not be shorter than {nameof(RetryBaseDelay)} "
                + $"({RetryBaseDelay}).",
                [nameof(RetryMaxDelay)]);
        }
    }
}
