using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Responses;

/// <summary>An order's payment: where it is and where the buyer pays.</summary>
public sealed record PaymentResponse
{
    /// <summary>The payment's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d50</example>
    public required PaymentId PaymentId { get; init; }

    /// <summary>The order paid for.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required OrderId OrderId { get; init; }

    /// <summary>Where the payment is.</summary>
    /// <example>Pending</example>
    public required PaymentState State { get; init; }

    /// <summary>The amount, in cents of the currency.</summary>
    /// <example>5000</example>
    public required int AmountInCents { get; init; }

    /// <summary>ISO 4217.</summary>
    /// <example>EUR</example>
    public required string Currency { get; init; }

    /// <summary>The PSP's payment page: send the buyer here while pending (absent until the session is open).</summary>
    /// <example>http://localhost:5280/sessions/sess_0193a6f2</example>
    public Uri? RedirectUrl { get; init; }

    /// <summary>The PSP's reason, when it failed.</summary>
    /// <example>card-declined</example>
    public string? FailureReason { get; init; }

    /// <summary>Whether a refund was asked for.</summary>
    /// <example>false</example>
    public required bool IsRefundRequested { get; init; }

    /// <summary>When it was started (checkout), UTC.</summary>
    /// <example>2026-12-11T09:01:00+00:00</example>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>When it succeeded, failed or was cancelled, UTC.</summary>
    /// <example>2026-12-11T09:03:00+00:00</example>
    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>When it was refunded, UTC.</summary>
    /// <example>2026-12-12T10:00:00+00:00</example>
    public DateTimeOffset? RefundedAt { get; init; }

    /// <summary>The version (the ETag).</summary>
    /// <example>2</example>
    public required long Version { get; init; }
}
