using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

// At start and not at the first dispatch: a wrong or duplicate type, and a part that the installed channels need.
internal sealed class NotificationsStartCheck(
    IServiceProvider services,
    IServiceProviderIsService registered
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var types = services.GetRequiredService<NotificationTypes>();
        var hasDigestStore = registered.IsService(typeof(INotificationDigestStore));
        var hasSigner = registered.IsService(typeof(INotificationLinkSigner));
        if (hasDigestStore && hasSigner)
            return;

        await using var scope = services.CreateAsyncScope();
        var installed = scope.ServiceProvider.GetServices<INotificationChannel>().Select(c => c.Key).ToHashSet();
        foreach (var type in types.All)
        {
            if (!hasDigestStore && installed.Contains(NotificationChannels.Mail) && HasSummaries(type))
                throw new InvalidOperationException(MissingNotificationPart.DigestStore(type.Key));

            if (!hasSigner && installed.Contains(NotificationChannels.Mail) && HasDirectLinks(type))
                throw new InvalidOperationException(MissingNotificationPart.LinkSigner);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static bool HasSummaries(NotificationTypeDefinition type) =>
        type.Channels.Contains(NotificationChannels.Mail)
        && (type.DefaultMailFrequency.IsSummary || type.MailChoices.Any(c => c.IsSummary));

    private static bool HasDirectLinks(NotificationTypeDefinition type) =>
        type.Channels.Contains(NotificationChannels.Mail) && type.Actions.Any(a => a.CanRunDirectly);
}

internal static class MissingNotificationPart
{
    public const string LinkSigner =
        $"Direct links in notification mails need an {nameof(INotificationLinkSigner)}: register one, or set no "
        + "CanRunDirectly on the actions of types with the mail channel.";

    public const string DigestSender =
        $"Summary mails need an {nameof(INotificationDigestSender)}: add the mail channel "
        + "(AddModeratoNotificationMail) or register one.";

    public static string DigestStore(string? typeKey = null) =>
        (typeKey is null ? "Summary mails need" : $"Notification type '{typeKey}' can go out as a summary mail: that "
            + "needs") + $" an {nameof(INotificationDigestStore)}. Register one.";
}
