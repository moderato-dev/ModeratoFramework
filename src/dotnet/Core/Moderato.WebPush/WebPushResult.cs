namespace Moderato.WebPush;

/// <summary>What the push service answered.</summary>
public enum WebPushOutcome
{
    /// <summary>The push service accepted the message (it is not proof that the device showed it).</summary>
    Delivered,

    /// <summary>The subscription is gone (404 or 410): the user removed it. Remove it from the store.</summary>
    SubscriptionGone,

    /// <summary>Not accepted; <see cref="WebPushResult.StatusCode"/> says why. A 429 or 5xx can be retried.</summary>
    Failed,
}

/// <summary>The result of one send.</summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="StatusCode">The HTTP status of the push service.</param>
/// <param name="RetryAfter">When the push service asked to try again.</param>
public sealed record WebPushResult(WebPushOutcome Outcome, int StatusCode, TimeSpan? RetryAfter = null);
