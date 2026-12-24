using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// A module's subscription to an integration event (<c>m.On&lt;TEvent&gt;().HandleWith&lt;THandler&gt;()</c>).
/// </summary>
/// <param name="Name">Unique name <c>&lt;module&gt;.&lt;messageType&gt;</c>
/// (<c>orders.payments.payment-succeeded.v1</c>); the inbox key and the transport's subscription.</param>
/// <param name="Module">The consuming module.</param>
/// <param name="MessageType">The wire name it takes.</param>
/// <param name="EventType">The CLR type the body is deserialised to.</param>
/// <param name="HandlerType">The <see cref="IIntegrationEventHandler{TEvent}"/>; for a timeout the framework's shared
/// subscriber.</param>
public sealed record MessageSubscription(
    string Name,
    string Module,
    string MessageType,
    Type EventType,
    Type HandlerType
)
{
    /// <summary>
    /// The job a timeout subscription schedules (<c>m.On&lt;TEvent&gt;().ScheduleTimeout&lt;TJob, TArgs&gt;(...)</c>);
    /// otherwise <see langword="null"/>.
    /// </summary>
    public Type? TimeoutJob { get; init; }
}
