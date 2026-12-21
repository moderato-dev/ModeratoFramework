using System.Collections.Concurrent;

namespace FakePsp;

/// <summary>A checkout session: open until the buyer pays or declines, or the merchant cancels it.</summary>
public sealed class CheckoutSession(
    string id,
    string reference,
    string merchantAccount,
    int amountInCents,
    string currency,
    string description
)
{
    public string Id { get; } = id;

    public string Reference { get; } = reference;

    public string MerchantAccount { get; } = merchantAccount;

    public int AmountInCents { get; } = amountInCents;

    public string Currency { get; } = currency;

    public string Description { get; } = description;

    /// <summary><c>open</c>, <c>paid</c>, <c>declined</c>, <c>cancelled</c> or <c>refunded</c>.</summary>
    public string Status { get; set; } = "open";

    public string? RefundId { get; set; }
}

/// <summary>Sessions in memory, by ID and by idempotency key (the app's payment ID).</summary>
public sealed class Sessions
{
    private readonly ConcurrentDictionary<string, CheckoutSession> byId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CheckoutSession> byKey = new(StringComparer.Ordinal);

    /// <summary>The session of <paramref name="idempotencyKey"/>, opened once.</summary>
    public CheckoutSession Open(string idempotencyKey, Func<CheckoutSession> create)
    {
        var session = byKey.GetOrAdd(idempotencyKey, _ => create());
        byId.TryAdd(session.Id, session);
        return session;
    }

    public CheckoutSession? Find(string id) => byId.GetValueOrDefault(id);
}
