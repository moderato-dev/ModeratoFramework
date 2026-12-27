using System.Collections.ObjectModel;

namespace Moderato.Messaging;

/// <summary>
/// An integration event on the wire, shaped like a CloudEvent: what the outbox stores and every transport carries.
/// Equality compares <see cref="Body"/> and <see cref="Headers"/> by reference; compare <see cref="MessageId"/>
/// instead.
/// </summary>
public sealed record MessageEnvelope
{
    /// <summary>Unique ID (Guid v7), the same on every delivery: the consumer's idempotency key (inbox).</summary>
    public required Guid MessageId { get; init; }

    /// <summary>
    /// Stable wire name <c>&lt;module&gt;.&lt;event&gt;.v&lt;n&gt;</c> (<c>payments.payment-succeeded.v1</c>); never
    /// the CLR type name.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>The publishing module (<c>payments</c>).</summary>
    public required string Source { get; init; }

    /// <summary>When the event was published (UTC, from <see cref="TimeProvider"/>).</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The event as UTF-8 JSON.</summary>
    public required ReadOnlyMemory<byte> Body { get; init; }

    /// <summary>
    /// The captured context (<c>IContextPropagator.Capture()</c>): trace, tenant, user ID, audit scope, culture. Never
    /// tokens.
    /// </summary>
    public IReadOnlyDictionary<string, string> Headers { get; init; } = ReadOnlyDictionary<string, string>.Empty;

    /// <summary>
    /// Messages with the same key are delivered in order (normally the aggregate ID); <see langword="null"/> =
    /// unordered.
    /// </summary>
    public string? PartitionKey { get; init; }
}
