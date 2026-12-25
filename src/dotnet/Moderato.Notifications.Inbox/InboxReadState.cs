namespace Moderato.Notifications.Inbox;

internal sealed class InboxReadState(
    INotificationInboxStore store
) : INotificationReadState
{
    public Task<bool> IsReadAsync(Guid notificationId, CancellationToken cancellationToken) =>
        store.IsHandledAsync(notificationId, cancellationToken);
}
