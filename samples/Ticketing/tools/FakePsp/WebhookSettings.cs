namespace FakePsp;

// The app's section (Payments.Infrastructure.FakePsp): both processes read the same user secret.
public sealed class WebhookSettings
{
    public const string Section = "Payments:FakePsp";

    public static readonly string WebhookSecretKey = ConfigurationPath.Combine(Section, nameof(WebhookSecret));

    public string WebhookSecret { get; set; } = "";
}
