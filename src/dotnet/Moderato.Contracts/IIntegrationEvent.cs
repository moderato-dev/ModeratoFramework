using System.Diagnostics.CodeAnalysis;

namespace Moderato.Contracts;

/// <summary>
/// Marker for an event one module publishes to other modules or services, used in constraints (<c>IOutbox.Publish</c>,
/// handlers). Implement <see cref="IIntegrationEvent{TSelf}"/>, which adds the wire name; this marker exists because an
/// interface with a static abstract member cannot be a type argument (CS8920).
/// </summary>
[SuppressMessage(
    "Design",
    "CA1040:Avoid empty interfaces",
    Justification = "Marker type: tags integration events for the outbox and message handlers.")]
public interface IIntegrationEvent;

/// <summary>
/// An event one module publishes to other modules or services: a plain record in the publisher's
/// <c>Application.Contracts</c>; never carries domain types. The wire name is part of the contract, so publisher and
/// subscribers never repeat it as a string.
/// </summary>
/// <typeparam name="TSelf">The event itself.</typeparam>
[SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Justification = "Static abstract: the wire name is read from the type, as INumber<TSelf> does.")]
public interface IIntegrationEvent<TSelf> : IIntegrationEvent
    where TSelf : IIntegrationEvent<TSelf>
{
    /// <summary>
    /// The stable wire name <c>&lt;module&gt;.&lt;kebab-name&gt;.v&lt;n&gt;</c> (<c>orders.order-paid.v1</c>), starting
    /// with the publishing module's name (MOD0601 checks the shape). Survives a rename of the CLR type; a breaking
    /// change of the body is a new version (a new type).
    /// </summary>
    static abstract string MessageType { get; }
}
