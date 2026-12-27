namespace Moderato.Messaging;

/// <summary>
/// Whether this host receives its modules' subscriptions: registered by the transport adapter (in-process: always;
/// Azure Service Bus: <c>IsReceivingEnabled</c>). A host that only sends leaves them to another host (ADR-0044); the
/// convention tests read it.
/// </summary>
/// <param name="IsEnabled"><see langword="true"/> when the host runs its subscriptions.</param>
/// <param name="IsCrossProcess"><see langword="true"/> when the transport delivers between processes (Azure Service
/// Bus); <see langword="false"/> for in-process delivery, which never reaches another host.</param>
public sealed record MessageReceiving(bool IsEnabled, bool IsCrossProcess);
