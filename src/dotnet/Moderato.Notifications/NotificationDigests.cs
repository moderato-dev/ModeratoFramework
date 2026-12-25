using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>Sends the summary mails that are due: unread notifications of one user, grouped by type.</summary>
public sealed class NotificationDigestRunner(
    INotificationDigestStore store,
    INotificationDigestSender sender,
    INotificationUsers users
)
{
    /// <summary>Whether a summary on this schedule is due at <paramref name="now"/>, within the last hour.</summary>
    /// <param name="frequency">The schedule.</param>
    /// <param name="now">The time.</param>
    /// <param name="timeZone">The time zone of the user.</param>
    /// <returns><see langword="true"/> in the hour and on a day of the schedule.</returns>
    public static bool IsDue(NotificationFrequency frequency, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(frequency);
        ArgumentNullException.ThrowIfNull(timeZone);
        var local = TimeZoneInfo.ConvertTime(now, timeZone);
        return frequency.IsSummary && local.Hour == frequency.Hour && frequency.Days.Contains(local.DayOfWeek);
    }

    /// <summary>Sends every summary that is due; run it every hour.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The number of summary mails sent.</returns>
    public async Task<int> RunAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var sentCount = 0;
        var waiting = await store.PendingAsync(cancellationToken);
        foreach (var perUser in waiting.GroupBy(i => i.Delivery.UserId))
        {
            var user = await users.FindAsync(perUser.Key, cancellationToken);
            if (user is null || !TimeZoneInfo.TryFindSystemTimeZoneById(user.TimeZone, out var zone))
                continue;

            var due = perUser.Where(i => IsDue(i.Frequency, now, zone)).ToList();
            if (due.Count == 0)
                continue;

            var unread = new List<NotificationDelivery>();
            foreach (var item in due)
                if (!await store.IsReadAsync(item.Delivery.Id, cancellationToken))
                    unread.Add(item.Delivery);

            if (unread.Count > 0)
            {
                var groups = unread.GroupBy(d => d.TypeKey).ToList();
                await sender.SendAsync(new NotificationDigest(perUser.Key, user.Language, groups), cancellationToken);
                sentCount++;
            }

            await store.RemoveAsync(due.Select(i => i.Delivery.Id).ToList(), cancellationToken);
        }

        return sentCount;
    }
}
