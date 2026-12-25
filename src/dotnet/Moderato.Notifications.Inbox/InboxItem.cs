using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Inbox;

/// <summary>One notification in the inbox of a user, in one tenant (or none).</summary>
/// <param name="Id">The notification ID; the same on every channel.</param>
/// <param name="UserId">The recipient.</param>
/// <param name="TypeKey">The key of the notification type.</param>
/// <param name="Title">The translated title.</param>
/// <param name="Body">The translated body.</param>
/// <param name="CreatedAt">When it was sent.</param>
public sealed record InboxItem(
    Guid Id,
    string UserId,
    string TypeKey,
    string Title,
    string Body,
    DateTimeOffset CreatedAt
)
{
    /// <summary>The tenant; <see langword="null"/> in an app without tenants.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>The item it is about.</summary>
    public NotificationEntityLink? About { get; init; }

    /// <summary>The actions of the type.</summary>
    public IReadOnlyList<NotificationDeliveryAction> Actions { get; init; } = [];

    /// <summary>When the user first read it; <see langword="null"/> = unread. Kept once set.</summary>
    public DateTimeOffset? ReadAt { get; init; }

    /// <summary>The device that first read it.</summary>
    public string? ReadOnDevice { get; init; }

    /// <summary>When the user archived it.</summary>
    public DateTimeOffset? ArchivedAt { get; init; }

    /// <summary>Whether the summary mail may skip it: read or archived.</summary>
    public bool IsHandled => ReadAt is not null || ArchivedAt is not null;
}

/// <summary>When and on which device something was read.</summary>
/// <param name="At">The time.</param>
/// <param name="Device">The device name or ID the client sends.</param>
public sealed record InboxRead(DateTimeOffset At, string Device);

/// <summary>What to list: one user in one tenant.</summary>
/// <param name="UserId">The user.</param>
/// <param name="TenantId">The open tenant; <see langword="null"/> without tenants.</param>
/// <param name="IsArchived">Whether to list the archive instead of the inbox.</param>
/// <param name="Skip">Items to skip.</param>
/// <param name="Take">Items to return.</param>
public sealed record InboxQuery(
    string UserId,
    Guid? TenantId,
    bool IsArchived,
    int Skip,
    int Take
);

/// <summary>A page of the list, newest first.</summary>
/// <param name="Items">The items.</param>
/// <param name="HasMore">Whether more follow.</param>
public sealed record InboxPage(IReadOnlyList<InboxItem> Items, bool HasMore);

/// <summary>What the bell needs: the unread count and how often to ask again.</summary>
/// <param name="UnreadCount">Unread items in the inbox.</param>
/// <param name="PollIntervalSeconds">The interval the client app set.</param>
public sealed record InboxState(int UnreadCount, int PollIntervalSeconds);
