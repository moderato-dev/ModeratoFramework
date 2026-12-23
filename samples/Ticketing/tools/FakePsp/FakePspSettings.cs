namespace FakePsp;

public sealed class FakePspSettings
{
    public const string Section = "FakePsp";

    // The app's setting (Payments.Infrastructure.FakePsp): both processes read the same user secret.
    public const string WebhookSecretKey = "Payments:FakePsp:WebhookSecret";
    public Uri CallbackUrl { get; set; } = new("http://localhost:5180/api/payments/webhooks/fake-psp");
    public string WebhookSecret { get; set; } = "";
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);
}
