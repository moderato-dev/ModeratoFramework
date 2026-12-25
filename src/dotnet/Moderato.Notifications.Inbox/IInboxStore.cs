namespace Moderato.Notifications.Inbox;

/// <summary>Stores the inbox. Every read and change is scoped to one user and one tenant.</summary>
public interface IInboxStore
{
    /// <summary>Adds an item; an item with the same ID is ignored, so a retried send adds nothing twice.</summary>
    /// <param name="item">The item.</param>
    /// <param name="cancellationToken">Cancels the add.</param>
    /// <returns>A task.</returns>
    Task AddAsync(InboxItem item, CancellationToken cancellationToken);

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
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="id">The notification.</param>
    /// <param name="read">When and where.</param>
    /// <param name="cancellationToken">Cancels the change.</param>
    /// <returns><see langword="false"/> when the user has no such item.</returns>
    Task<bool> MarkReadAsync(
        string userId, Guid? tenantId, Guid id, InboxRead read, CancellationToken cancellationToken);

    /// <summary>Marks every unread item of the inbox read.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="read">When and where.</param>
    /// <param name="cancellationToken">Cancels the change.</param>
    /// <returns>How many items changed.</returns>
    Task<int> MarkAllReadAsync(
        string userId, Guid? tenantId, InboxRead read, CancellationToken cancellationToken);

    /// <summary>Moves one item to the archive.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="id">The notification.</param>
    /// <param name="at">When.</param>
    /// <param name="cancellationToken">Cancels the change.</param>
    /// <returns><see langword="false"/> when the user has no such item.</returns>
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
