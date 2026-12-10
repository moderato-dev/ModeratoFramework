namespace Moderato.Messaging.Abstractions;

/// <summary>An integration event a module publishes (<c>m.Publishes&lt;TEvent&gt;(messageType)</c>).</summary>
/// <param name="Module">The publishing module; the envelope's <see cref="MessageEnvelope.Source"/>.</param>
/// <param name="MessageType">The wire name (<c>payments.payment-succeeded.v1</c>), starting with the module name.</param>
/// <param name="EventType">The CLR type in the module's <c>Application.Contracts</c>.</param>
public sealed record MessagePublication(string Module, string MessageType, Type EventType);
