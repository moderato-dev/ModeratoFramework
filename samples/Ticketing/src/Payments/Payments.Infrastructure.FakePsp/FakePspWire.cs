namespace Payments.Infrastructure.FakePsp;

public sealed record FakePspSessionRequest(
    string Reference,
    string MerchantAccount,
    int AmountInCents,
    string Currency,
    string Description,
    Uri ReturnUrl
);

public sealed record FakePspSessionResponse(string Id, Uri Url);
public sealed record FakePspRefundRequest(int AmountInCents);
public sealed record FakePspRefundResponse(string Id);

public sealed record FakePspNotification(
    string? Id,
    string? Type,
    string? MerchantAccount,
    string? SessionId,
    string? Reference,
    string? Reason
);
