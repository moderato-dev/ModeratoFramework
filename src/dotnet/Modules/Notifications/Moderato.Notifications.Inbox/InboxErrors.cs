using Moderato.Results;

namespace Moderato.Notifications.Inbox;

/// <summary>What can go wrong when a user works with the inbox.</summary>
public static class InboxErrors
{
    /// <summary>The user has no such notification in the open tenant.</summary>
    /// <param name="NotificationId">The ID.</param>
    public sealed record NotFound(Guid NotificationId) : NotFoundError("notifications.not-found");
}
