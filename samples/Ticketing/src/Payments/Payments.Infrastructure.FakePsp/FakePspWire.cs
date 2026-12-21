namespace Payments.Infrastructure.FakePsp;

/// <summary>Body of <c>POST sessions</c>.</summary>
/// <param name="Reference">Our reference: the payment's ID (echoed in notifications).</param>
/// <param name="MerchantAccount">The organiser's account at the PSP: the tenant.</param>
/// <param name="AmountInCents">The amount.</param>
/// <param name="Currency">ISO 4217.</param>
/// <param name="Description">Shown to the buyer.</param>
public sealed record FakePspSessionRequest(
    string Reference,
    string MerchantAccount,
    int AmountInCents,
    string Currency,
    string Description);

/// <summary>Answer to <c>POST sessions</c>.</summary>
/// <param name="Id">The session's ID.</param>
/// <param name="Url">The payment page.</param>
public sealed record FakePspSessionResponse(string Id, Uri Url);

/// <summary>Body of <c>POST sessions/{id}/refunds</c>.</summary>
/// <param name="AmountInCents">The amount to pay back.</param>
public sealed record FakePspRefundRequest(int AmountInCents);

/// <summary>Answer to <c>POST sessions/{id}/refunds</c>.</summary>
/// <param name="Id">The refund's ID.</param>
public sealed record FakePspRefundResponse(string Id);

/// <summary>A webhook notification (signed: <see cref="FakePspWebhookSignature"/>).</summary>
/// <param name="Id">The event ID: the same on a redelivery.</param>
/// <param name="Type"><c>session.paid</c> or <c>session.declined</c>.</param>
/// <param name="MerchantAccount">The session's merchant account.</param>
/// <param name="SessionId">The session.</param>
/// <param name="Reference">Our reference (the payment's ID).</param>
/// <param name="Reason">Why it was declined.</param>
public sealed record FakePspNotification(
    string? Id,
    string? Type,
    string? MerchantAccount,
    string? SessionId,
    string? Reference,
    string? Reason);
