using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.FakePsp;

public sealed class FakePspOptions
{
    public const string Section = "Payments:FakePsp";
    public const string OrderIdPlaceholder = "{orderId}";
    public string WebhookSecret { get; set; } = string.Empty;
    public Uri? ReturnUrl { get; set; }
    public TimeSpan SignatureTolerance { get; set; } = TimeSpan.FromMinutes(5);

    public Uri ReturnUrlOf(OrderId orderId) => new(ReturnUrl!.OriginalString.Replace(
        OrderIdPlaceholder,
        orderId.ToString(),
        StringComparison.Ordinal));

    internal bool HasReturnUrl =>
        ReturnUrl is { IsAbsoluteUri: true } url
        && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)
        && url.OriginalString.Contains(OrderIdPlaceholder, StringComparison.Ordinal);
}
