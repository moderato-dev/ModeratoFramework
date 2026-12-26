using Microsoft.Extensions.Options;

namespace Moderato.Notifications.Inbox;

/// <summary>What a user does with the inbox: look, read, archive. Reads keep when and on which device.</summary>
public sealed class InboxService(
    INotificationInboxStore store,
    IOptions<InboxOptions> options,
    TimeProvider time
)
{
    /// <summary>The largest page.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Reads what the bell needs.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The open tenant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The unread count and the poll interval.</returns>
    public async Task<InboxState> GetStateAsync(string userId, Guid? tenantId, CancellationToken cancellationToken) =>
        new(
            await store.UnreadCountAsync(userId, tenantId, cancellationToken),
            (int)Math.Ceiling(options.Value.PollInterval!.Value.TotalSeconds));

    /// <summary>Reads one item: the detail screen.</summary>
    public Task<InboxItem?> GetAsync(string userId, Guid? tenantId, Guid id, CancellationToken cancellationToken) =>
        store.GetAsync(userId, tenantId, id, cancellationToken);

    /// <summary>Lists the inbox or the archive.</summary>
    public Task<InboxPage> ListAsync(
        string userId, Guid? tenantId, bool isArchived, int skip, int take, CancellationToken cancellationToken) =>
        store.ListAsync(
            new InboxQuery(userId, tenantId, isArchived, Math.Max(0, skip), Math.Clamp(take, 1, MaxPageSize)),
            cancellationToken);

    /// <summary>Marks one item read.</summary>
    public Task<bool> MarkReadAsync(
        string userId, Guid? tenantId, Guid id, string device, CancellationToken cancellationToken) =>
        store.MarkReadAsync(userId, tenantId, id, ReadNow(device), cancellationToken);

    /// <summary>Marks the whole inbox read.</summary>
    public Task<int> MarkAllReadAsync(
        string userId, Guid? tenantId, string device, CancellationToken cancellationToken) =>
        store.MarkAllReadAsync(userId, tenantId, ReadNow(device), cancellationToken);

    /// <summary>Archives one item.</summary>
    public Task<bool> ArchiveAsync(string userId, Guid? tenantId, Guid id, CancellationToken cancellationToken) =>
        store.ArchiveAsync(userId, tenantId, id, time.GetUtcNow(), cancellationToken);

    private InboxRead ReadNow(string device)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(device);
        return new InboxRead(time.GetUtcNow(), device.Trim()[..Math.Min(device.Trim().Length, 100)]);
    }
}
