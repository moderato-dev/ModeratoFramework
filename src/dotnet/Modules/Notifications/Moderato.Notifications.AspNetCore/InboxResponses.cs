using Moderato.Notifications.Abstractions;
using Moderato.Notifications.Inbox;

namespace Moderato.Notifications.AspNetCore;

/// <summary>An inbox item as the browser gets it.</summary>
/// <param name="Id">The notification ID.</param>
/// <param name="TypeKey">The key of the type.</param>
/// <param name="Title">The translated title.</param>
/// <param name="Body">The translated body.</param>
/// <param name="CreatedAt">When it was sent.</param>
/// <param name="About">The item it is about.</param>
/// <param name="Actions">The actions of the type.</param>
/// <param name="IsRead">Whether it was read on any device.</param>
/// <param name="ReadAt">When it was first read.</param>
/// <param name="ReadOnDevice">The device that first read it.</param>
/// <param name="ArchivedAt">When it was archived.</param>
public sealed record InboxItemResponse(
    Guid Id,
    string TypeKey,
    string Title,
    string Body,
    DateTimeOffset CreatedAt,
    NotificationEntityLink? About,
    IReadOnlyList<NotificationDeliveryAction> Actions,
    bool IsRead,
    DateTimeOffset? ReadAt,
    string? ReadOnDevice,
    DateTimeOffset? ArchivedAt
);

/// <summary>A page of the inbox.</summary>
/// <param name="Items">The items, newest first.</param>
/// <param name="HasMore">Whether more follow.</param>
public sealed record InboxListResponse(IReadOnlyList<InboxItemResponse> Items, bool HasMore);

/// <summary>What the browser sends to say which device reads.</summary>
/// <param name="Device">The device name or a random ID the browser keeps.</param>
public sealed record InboxDeviceRequest(string? Device);

internal static class InboxMappings
{
    public static InboxItemResponse ToResponse(this InboxItem item) =>
        new(
            item.Id, item.TypeKey, item.Title, item.Body, item.CreatedAt, item.About, item.Actions,
            item.ReadAt is not null, item.ReadAt, item.ReadOnDevice, item.ArchivedAt);

    public static InboxListResponse ToResponse(this InboxPage page) =>
        new([.. page.Items.Select(ToResponse)], page.HasMore);
}
