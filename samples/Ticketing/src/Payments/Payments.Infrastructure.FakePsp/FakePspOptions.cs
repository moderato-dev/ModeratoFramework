namespace Payments.Infrastructure.FakePsp;

public sealed class FakePspOptions
{
    public const string Section = "Payments:FakePsp";
    public string WebhookSecret { get; set; } = string.Empty;
    public TimeSpan SignatureTolerance { get; set; } = TimeSpan.FromMinutes(5);
}
