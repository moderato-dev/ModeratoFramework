namespace Moderato.WebPush;

/// <summary>How urgent a message is for the push service (RFC 8030).</summary>
public enum WebPushUrgency
{
    /// <summary>Only on wifi and charging.</summary>
    VeryLow,

    /// <summary>On wifi or charging.</summary>
    Low,

    /// <summary>The default.</summary>
    Normal,

    /// <summary>Now, even with a low battery.</summary>
    High,
}

/// <summary>Delivery settings of one message.</summary>
public sealed class WebPushSendOptions
{
    /// <summary>How long the push service keeps the message when the device is offline; default one day.</summary>
    public TimeSpan TimeToLive { get; init; } = TimeSpan.FromDays(1);

    /// <summary>The urgency.</summary>
    public WebPushUrgency Urgency { get; init; } = WebPushUrgency.Normal;

    /// <summary>A newer message with the same topic replaces a waiting one; at most 32 characters.</summary>
    public string? Topic { get; init; }
}
