using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.FakePsp;

public sealed class FakePspOptions
{
    public const string Section = "Payments:FakePsp";
    public const string OrderIdPlaceholder = "{orderId}";
    public string WebhookSecret { get; set; } = string.Empty;
    public string ReturnUrl { get; set; } = string.Empty;
    public TimeSpan SignatureTolerance { get; set; } = TimeSpan.FromMinutes(5);

    public Uri ReturnUrlOf(OrderId orderId) =>
        new(ReturnUrl.Replace(OrderIdPlaceholder, orderId.ToString(), StringComparison.Ordinal));

    internal bool HasReturnUrl =>
        ReturnUrl.Contains(OrderIdPlaceholder, StringComparison.Ordinal)
        && Uri.TryCreate(
            ReturnUrl.Replace(OrderIdPlaceholder, "0", StringComparison.Ordinal),
            UriKind.Absolute,
            out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);
}
