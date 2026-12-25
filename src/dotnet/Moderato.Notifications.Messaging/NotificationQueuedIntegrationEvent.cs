using System.Diagnostics.CodeAnalysis;
using Moderato.Contracts;

namespace Moderato.Notifications.Messaging;

/// <summary>One notification on its way from the outbox of a module to the dispatcher, as
/// <c>&lt;module&gt;.notification-queued.v1</c> (<see cref="MessageTypeOf"/>). Not sealed: each module publishes its
/// own derived type.</summary>
[SuppressMessage("Design", "CA1052", Justification = "Derived per module.")]
public record NotificationQueuedIntegrationEvent : IIntegrationEvent
{
    /// <summary>The message type after the module name.</summary>
    public const string MessageTypeSuffix = "notification-queued.v1";

    /// <summary>The queued notification as JSON.</summary>
    public required string Payload { get; init; }

    /// <summary>The wire name of the notifications queued by <paramref name="module"/>.</summary>
    /// <param name="module">The module name.</param>
    /// <returns>The wire name.</returns>
    public static string MessageTypeOf(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        return $"{module}.{MessageTypeSuffix}";
    }
}

// The messaging registry allows one publisher per event type: a CLR type per module with the JSON of the base.
internal sealed record ModuleNotificationQueued<TModule> : NotificationQueuedIntegrationEvent;
