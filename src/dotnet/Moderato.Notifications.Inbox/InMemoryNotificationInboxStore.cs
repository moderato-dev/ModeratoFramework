using System.Collections.Concurrent;

namespace Moderato.Notifications.Inbox;

/// <summary>Keeps the inbox in memory: for development and tests. It loses everything at a restart.</summary>
public sealed class InMemoryNotificationInboxStore : INotificationInboxStore
{
    private readonly ConcurrentDictionary<Guid, InboxItem> _items = new();

    /// <inheritdoc />
    public Task AddAsync(InboxItem item, CancellationToken cancellationToken)
    {
        _items.TryAdd(item.Id, item);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<InboxItem?> GetAsync(string userId, Guid? tenantId, Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Of(userId, tenantId).FirstOrDefault(i => i.Id == id));

    /// <inheritdoc />
    public Task<InboxPage> ListAsync(InboxQuery query, CancellationToken cancellationToken)
    {
        var rows = Of(query.UserId, query.TenantId)
            .Where(i => (i.ArchivedAt is not null) == query.IsArchived)
            .OrderByDescending(i => i.CreatedAt)
            .Skip(query.Skip)
            .Take(query.Take + 1)
            .ToList();
        return Task.FromResult(new InboxPage(rows.Take(query.Take).ToList(), rows.Count > query.Take));
    }

    /// <inheritdoc />
    public Task<int> UnreadCountAsync(string userId, Guid? tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(Of(userId, tenantId).Count(i => !i.IsHandled));

    /// <inheritdoc />
    public Task<bool> MarkReadAsync(
        string userId, Guid? tenantId, Guid id, InboxRead read, CancellationToken cancellationToken) =>
        Task.FromResult(Change(userId, tenantId, id, item => MarkRead(item, read)));

    /// <inheritdoc />
    public Task<int> MarkAllReadAsync(
        string userId, Guid? tenantId, InboxRead read, CancellationToken cancellationToken)
    {
        var unread = Of(userId, tenantId).Where(i => i.ReadAt is null && i.ArchivedAt is null).ToList();
        return Task.FromResult(unread.Count(i => Change(userId, tenantId, i.Id, item => MarkRead(item, read))));
    }

    /// <inheritdoc />
    public Task<bool> ArchiveAsync(
        string userId, Guid? tenantId, Guid id, DateTimeOffset at, CancellationToken cancellationToken) =>
        Task.FromResult(Change(userId, tenantId, id, item => item with { ArchivedAt = item.ArchivedAt ?? at }));

    /// <inheritdoc />
    public Task<bool> IsHandledAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_items.TryGetValue(id, out var item) && item.IsHandled);

    /// <inheritdoc />
    public Task<int> DeleteCreatedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        Task.FromResult(_items.Values.Where(i => i.CreatedAt < cutoff).Count(i => _items.TryRemove(i.Id, out _)));

    private static InboxItem MarkRead(InboxItem item, InboxRead read) =>
        item.ReadAt is null ? item with { ReadAt = read.At, ReadOnDevice = read.Device } : item;

    private IEnumerable<InboxItem> Of(string userId, Guid? tenantId) =>
        _items.Values.Where(i => i.UserId == userId && i.TenantId == tenantId);

    private bool Change(string userId, Guid? tenantId, Guid id, Func<InboxItem, InboxItem> change)
    {
        if (!_items.TryGetValue(id, out var item) || item.UserId != userId || item.TenantId != tenantId)
            return false;

        _items[id] = change(item);
        return true;
    }
}
