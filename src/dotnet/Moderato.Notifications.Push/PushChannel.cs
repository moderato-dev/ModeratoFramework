using Microsoft.Extensions.Logging;
using Moderato.Notifications.Abstractions;
using Moderato.WebPush;

namespace Moderato.Notifications.Push;

/// <summary>Sends a notification to the devices of the user. A neutral type shows "You have a new message" on the
/// lock screen; a gone device is removed.</summary>
public sealed partial class PushChannel(
    IPushDeviceStore devices,
    IPushSender sender,
    INotificationTranslator translator,
    ILogger<PushChannel> logger
) : INotificationChannel
{
    /// <summary>The translation key of the neutral text.</summary>
    public const string NeutralTextKey = "notifications.push.neutral";

    /// <inheritdoc />
    public string Key => NotificationChannels.Push;

    /// <inheritdoc />
    public string NameKey => "notifications.channels.push";

    /// <inheritdoc />
    public async Task SendAsync(NotificationDelivery delivery, CancellationToken cancellationToken)
    {
        var payload = PayloadOf(delivery).ToBytes();
        foreach (var device in await devices.ForUserAsync(delivery.UserId, cancellationToken))
        {
            WebPushResult result;
            try
            {
                result = await sender.SendAsync(
                    new WebPushSubscription(device.Endpoint, device.P256dh, device.Auth), payload, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogFailed(exception, delivery.TypeKey);
                continue;
            }

            if (result.Outcome == WebPushOutcome.SubscriptionGone)
                await devices.RemoveAsync(device.Id, cancellationToken);
            else if (result.Outcome == WebPushOutcome.Failed)
                LogFailed(result.StatusCode, delivery.TypeKey);
        }
    }

    private PushPayload PayloadOf(NotificationDelivery delivery)
    {
        var url = new Uri(NotificationPaths.Detail(delivery.Id), UriKind.Relative);
        return delivery.LockScreen == NotificationLockScreen.Details
            ? new PushPayload(delivery.Id, delivery.TypeKey, delivery.Title, delivery.Body, url)
            : new PushPayload(
                delivery.Id, delivery.TypeKey,
                translator.Translate(NotificationText.Of(NeutralTextKey), delivery.Language), "", url);
    }

    [LoggerMessage(1, LogLevel.Warning, "Push for {Type} was not accepted by the push service (status {Status})")]
    private partial void LogFailed(int status, string type);

    [LoggerMessage(2, LogLevel.Warning, "Push for {Type} to one device threw; the other devices still get it")]
    private partial void LogFailed(Exception exception, string type);
}
