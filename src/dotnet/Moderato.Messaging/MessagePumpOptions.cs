using System.ComponentModel.DataAnnotations;

namespace Moderato.Messaging;

/// <summary>
/// Settings of the message pump (consumer side), section <see cref="SectionName"/>; validated on start.
/// </summary>
public sealed class MessagePumpOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Messaging:Pump";

    /// <summary>
    /// Handler runs per delivery when it returns <c>MessageOutcome.Retry</c> (each in a fresh scope: reload, apply,
    /// save). After the last one the delivery fails and the transport redelivers with backoff.
    /// </summary>
    [Range(1, 100)]
    public int MaxHandlerAttempts { get; set; } = 3;
}
