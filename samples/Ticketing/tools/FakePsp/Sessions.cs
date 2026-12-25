using System.Collections.Concurrent;

namespace FakePsp;

public sealed class CheckoutSession(
    string id,
    string reference,
    string merchantAccount,
    int amountInCents,
    string currency,
    string description,
    Uri? returnUrl
)
{
    public string Id { get; } = id;

    public string Reference { get; } = reference;

    public string MerchantAccount { get; } = merchantAccount;

    public int AmountInCents { get; } = amountInCents;

    public string Currency { get; } = currency;

    public string Description { get; } = description;

    public Uri? ReturnUrl { get; } = returnUrl;

    public string Status { get; set; } = "open";

    public string? RefundId { get; set; }
}

public sealed class Sessions
{
    private readonly ConcurrentDictionary<string, CheckoutSession> byId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CheckoutSession> byKey = new(StringComparer.Ordinal);

    public CheckoutSession Open(string idempotencyKey, Func<CheckoutSession> create)
    {
        var session = byKey.GetOrAdd(idempotencyKey, _ => create());
        byId.TryAdd(session.Id, session);
        return session;
    }

    public CheckoutSession? Find(string id) => byId.GetValueOrDefault(id);
}
