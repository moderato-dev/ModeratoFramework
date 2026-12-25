namespace Moderato.Notifications.Inbox;

/// <summary>Stores the inbox. Every read and change is scoped to one user and one tenant.</summary>
public interface INotificationInboxStore
{
    /// <summary>Adds an item; an item with the same ID is ignored, so a retried send adds nothing twice.</summary>
    /// <param name="item">The item.</param>
    /// <param name="cancellationToken">Cancels the add.</param>
    /// <returns>A task.</returns>
    Task AddAsync(InboxItem item, CancellationToken cancellationToken);

    /// <summary>Reads one item, also an archived one; <see langword="null"/> when it is not there.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="id">The notification.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<InboxItem?> GetAsync(string userId, Guid? tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>Lists the inbox or the archive, newest first.</summary>
    /// <param name="query">What to list.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<InboxPage> ListAsync(InboxQuery query, CancellationToken cancellationToken);

    /// <summary>Counts the unread items of the inbox.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The count.</returns>
    Task<int> UnreadCountAsync(string userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>Marks one item read; an item that was read keeps its first time and device.</summary>
    Task<bool> MarkReadAsync(
        string userId, Guid? tenantId, Guid id, InboxRead read, CancellationToken cancellationToken);

    /// <summary>Marks every unread item of the inbox read.</summary>
    Task<int> MarkAllReadAsync(
        string userId, Guid? tenantId, InboxRead read, CancellationToken cancellationToken);

    /// <summary>Moves one item to the archive.</summary>
    Task<bool> ArchiveAsync(
        string userId, Guid? tenantId, Guid id, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Whether the item is read or archived, on any device.</summary>
    /// <param name="id">The notification.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true"/> when handled; an unknown item is not.</returns>
    Task<bool> IsHandledAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes the items created before a time, read or not.</summary>
    /// <param name="cutoff">The time.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>How many items were deleted.</returns>
    Task<int> DeleteCreatedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
}
