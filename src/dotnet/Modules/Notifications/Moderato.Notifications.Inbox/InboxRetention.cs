using Microsoft.Extensions.Options;

namespace Moderato.Notifications.Inbox;

/// <summary>Deletes items older than the retention. The app runs it from a job, for example daily.</summary>
public sealed class InboxRetention(
    INotificationInboxStore store,
    IOptions<InboxOptions> options
)
{
    /// <summary>Deletes what is past its retention.</summary>
    /// <param name="now">The time now.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>How many items were deleted.</returns>
    public Task<int> RunAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        store.DeleteCreatedBeforeAsync(now - options.Value.Retention!.Value, cancellationToken);
}
