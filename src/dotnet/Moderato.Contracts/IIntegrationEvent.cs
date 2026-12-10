using System.Diagnostics.CodeAnalysis;

namespace Moderato.Contracts;

/// <summary>Marker for an event one module publishes to other modules or services. Lives in the publisher's contracts package; never carries domain types.</summary>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "Marker type: tags integration events for the outbox and message handlers.")]
public interface IIntegrationEvent;
