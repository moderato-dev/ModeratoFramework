using System.Diagnostics.CodeAnalysis;
using Moderato.Contracts;

namespace Moderato.Mail.Messaging;

/// <summary>One mail on its way from the outbox of a module to the mail module, as
/// <c>&lt;module&gt;.mail-queued.v1</c> (<see cref="MessageTypeOf"/>). It holds only the encrypted mail: nothing
/// readable. Not sealed: each module publishes its own derived type.</summary>
[SuppressMessage("Design", "CA1052", Justification = "Derived per module.")]
public record MailQueuedIntegrationEvent : IIntegrationEvent
{
    /// <summary>The message type after the module name.</summary>
    public const string MessageTypeSuffix = "mail-queued.v1";

    /// <summary>The mail, encrypted (<c>IMailVault</c>), recipient included.</summary>
    public required string Payload { get; init; }

    /// <summary>The wire name of the mails queued by <paramref name="module"/>.</summary>
    /// <param name="module">The module name.</param>
    /// <returns>The wire name.</returns>
    public static string MessageTypeOf(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        return $"{module}.{MessageTypeSuffix}";
    }
}

// The messaging registry allows one publisher per event type: a CLR type per module with the JSON of the base.
internal sealed record ModuleMailQueued<TModule> : MailQueuedIntegrationEvent;
