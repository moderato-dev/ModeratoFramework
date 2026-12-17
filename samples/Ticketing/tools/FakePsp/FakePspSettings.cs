namespace FakePsp;

/// <summary>Section <c>FakePsp</c>: where and how the webhook goes.</summary>
public sealed class FakePspSettings
{
    public const string Section = "FakePsp";

    /// <summary>The app's webhook (<c>POST /api/payments/webhooks/fake-psp</c>).</summary>
    public Uri CallbackUrl { get; set; } = new("http://localhost:5180/api/payments/webhooks/fake-psp");

    /// <summary>Shared with the app (<c>Payments:FakePsp:WebhookSecret</c>).</summary>
    public string WebhookSecret { get; set; } = "";

    /// <summary>Wait before the one retry of a failed webhook.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);
}
