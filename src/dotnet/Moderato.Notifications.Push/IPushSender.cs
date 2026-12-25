using Moderato.WebPush;

namespace Moderato.Notifications.Push;

/// <summary>Sends one encrypted message to one device; <see cref="WebPushClient"/> does.</summary>
public interface IPushSender
{
    /// <summary>Sends the payload.</summary>
    /// <param name="subscription">The device.</param>
    /// <param name="payload">The bytes, at most 3993.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>What the push service answered.</returns>
    Task<WebPushResult> SendAsync(
        WebPushSubscription subscription, byte[] payload, CancellationToken cancellationToken);
}

internal sealed class WebPushSender(
    WebPushClient client
) : IPushSender
{
    public Task<WebPushResult> SendAsync(
        WebPushSubscription subscription, byte[] payload, CancellationToken cancellationToken) =>
        client.SendAsync(
            subscription, payload, new WebPushSendOptions { Urgency = WebPushUrgency.High }, cancellationToken);
}
