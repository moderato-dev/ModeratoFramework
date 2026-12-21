using System.Diagnostics.CodeAnalysis;

namespace Moderato.Domain;

/// <summary>
/// Marker for a fact that happened in the domain, raised by an <see cref="AggregateRoot"/>. Name events in the past
/// tense.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1040:Avoid empty interfaces",
    Justification = "Marker type: tags domain events for the outbox and handlers.")]
public interface IDomainEvent;
