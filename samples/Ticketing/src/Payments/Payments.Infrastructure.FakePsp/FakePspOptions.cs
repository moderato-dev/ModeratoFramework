namespace Payments.Infrastructure.FakePsp;

/// <summary>
/// The FakePsp settings (section <see cref="Section"/>); validated when first read (<c>AddFakePsp</c>).
/// </summary>
public sealed class FakePspOptions
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Payments:FakePsp";

    /// <summary>
    /// The secret shared with the PSP (at least 16 characters): notifications are signed with it (HMAC-SHA256). Key
    /// Vault or user secrets.
    /// </summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>
    /// How old (or how far ahead) a notification's signature timestamp may be, at most 1 hour: older ones are refused
    /// as replays.
    /// </summary>
    public TimeSpan SignatureTolerance { get; set; } = TimeSpan.FromMinutes(5);
}
