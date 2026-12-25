using System.Globalization;
using System.Net;
using System.Net.Http.Headers;

namespace Moderato.WebPush;

/// <summary>Encrypts and sends push messages. Register it with <c>AddModeratoWebPush</c>.</summary>
public sealed class WebPushClient
{
    private readonly HttpClient _http;
    private readonly VapidSigner _signer;
    private readonly TimeProvider _time;

    /// <summary>Creates a client; normally the container does.</summary>
    /// <param name="http">The client to the push services.</param>
    /// <param name="keys">The keys of the app.</param>
    /// <param name="subject">A <c>mailto:</c> or <c>https:</c> contact address.</param>
    /// <param name="time">The clock.</param>
    public WebPushClient(HttpClient http, VapidKeys keys, string subject, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(keys);
        var validSubject = subject.StartsWith("mailto:", StringComparison.Ordinal)
            || subject.StartsWith("https://", StringComparison.Ordinal);
        if (!validSubject)
            throw new ArgumentException("The subject must be a mailto: or https: address.", nameof(subject));

        _http = http;
        _time = time ?? TimeProvider.System;
        _signer = new VapidSigner(keys, subject, _time);
    }

    /// <summary>Sends one message.</summary>
    /// <param name="subscription">The subscription of the browser.</param>
    /// <param name="payload">The message, at most 3993 bytes; the service worker reads it.</param>
    /// <param name="options">Delivery settings.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>What the push service answered; a gone subscription is its own outcome.</returns>
    /// <exception cref="ArgumentException">The address is not a public https address, or a key is wrong.</exception>
    public async Task<WebPushResult> SendAsync(
        WebPushSubscription subscription,
        byte[] payload,
        WebPushSendOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        options ??= new WebPushSendOptions();
        var endpoint = PushEndpoint.Parse(subscription.Endpoint);
        if (options.Topic is { } topic && !IsTopic(topic))
            throw new ArgumentException("The topic is at most 32 characters of base64url.", nameof(options));

        var body = MessageEncryption.Encrypt(payload, subscription);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Content.Headers.ContentEncoding.Add("aes128gcm");
        request.Headers.TryAddWithoutValidation("Authorization", _signer.AuthorizationFor(endpoint));
        var ttl = (long)Math.Max(0, options.TimeToLive.TotalSeconds);
        request.Headers.TryAddWithoutValidation("TTL", ttl.ToString(CultureInfo.InvariantCulture));
        request.Headers.TryAddWithoutValidation("Urgency", options.Urgency switch
        {
            WebPushUrgency.VeryLow => "very-low",
            WebPushUrgency.Low => "low",
            WebPushUrgency.High => "high",
            _ => "normal",
        });
        if (options.Topic is not null)
            request.Headers.TryAddWithoutValidation("Topic", options.Topic);

        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        var status = (int)response.StatusCode;
        if (response.IsSuccessStatusCode)
            return new WebPushResult(WebPushOutcome.Delivered, status);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            return new WebPushResult(WebPushOutcome.SubscriptionGone, status);

        var retry = response.Headers.RetryAfter is { } after ? after.Delta ?? after.Date - _time.GetUtcNow() : null;
        return new WebPushResult(WebPushOutcome.Failed, status, retry);
    }

    /// <summary>Sends a text as UTF-8.</summary>
    /// <param name="subscription">The subscription of the browser.</param>
    /// <param name="message">The text, at most 3993 bytes as UTF-8.</param>
    /// <param name="options">Delivery settings.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>What the push service answered.</returns>
    public Task<WebPushResult> SendTextAsync(
        WebPushSubscription subscription,
        string message,
        WebPushSendOptions? options = null,
        CancellationToken cancellationToken = default)
        => SendAsync(subscription, System.Text.Encoding.UTF8.GetBytes(message), options, cancellationToken);

    private static bool IsTopic(string topic)
        => topic.Length is > 0 and <= 32 && topic.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
