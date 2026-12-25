namespace FakePsp;

public sealed record SessionRequest(
    string Reference,
    string MerchantAccount,
    int AmountInCents,
    string Currency,
    string? Description,
    Uri? ReturnUrl
);

public sealed record SessionResponse(string Id, Uri Url);
public sealed record RefundRequest(int AmountInCents);
public sealed record RefundResponse(string Id);

public sealed record Notification(
    string Id,
    string Type,
    string MerchantAccount,
    string SessionId,
    string Reference,
    string? Reason
);
