using System.Collections.Concurrent;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.InProcess;

/// <summary>
/// A thread-safe <see cref="IInboxStore"/> in memory. NOT durable: a restart forgets which messages were handled. Not tied to a
/// transaction either: <see cref="CompleteAsync"/> records at once. For tests and "no infrastructure" flow tests only;
/// production uses <c>Moderato.EntityFrameworkCore.Outbox</c>. Passes <c>InboxStoreContract</c>.
/// </summary>
public sealed class InMemoryInboxStore : IInboxStore
{
    private readonly ConcurrentDictionary<(string Subscription, Guid MessageId), byte> _completed = new();

    /// <summary>Whether <paramref name="messageId"/> was handled for <paramref name="subscription"/>.</summary>
    /// <param name="subscription">The subscription name.</param>
    /// <param name="messageId">The message ID.</param>
    /// <returns><see langword="true"/> once completed.</returns>
    public bool HasCompleted(string subscription, Guid messageId) => _completed.ContainsKey((subscription, messageId));

    /// <inheritdoc/>
    public Task<bool> TryBeginAsync(string subscription, Guid messageId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        return Task.FromResult(!HasCompleted(subscription, messageId));
    }

    /// <inheritdoc/>
    public Task CompleteAsync(string subscription, Guid messageId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        _completed.TryAdd((subscription, messageId), 0);
        return Task.CompletedTask;
    }
}
