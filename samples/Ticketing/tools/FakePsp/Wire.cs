namespace FakePsp;

/// <summary>Body of <c>POST /sessions</c>.</summary>
public sealed record SessionRequest(
    string Reference,
    string MerchantAccount,
    int AmountInCents,
    string Currency,
    string? Description);

/// <summary>Answer to <c>POST /sessions</c>.</summary>
public sealed record SessionResponse(string Id, Uri Url);

/// <summary>Body of <c>POST /sessions/{id}/refunds</c>.</summary>
public sealed record RefundRequest(int AmountInCents);

/// <summary>Answer to <c>POST /sessions/{id}/refunds</c>.</summary>
public sealed record RefundResponse(string Id);

/// <summary>The webhook body.</summary>
public sealed record Notification(
    string Id,
    string Type,
    string MerchantAccount,
    string SessionId,
    string Reference,
    string? Reason);
