using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Responses;

/// <summary>A payment in a list.</summary>
public sealed record PaymentListItem
{
    /// <summary>The payment's ID.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d50</example>
    public required PaymentId PaymentId { get; init; }

    /// <summary>The order paid for.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required OrderId OrderId { get; init; }

    /// <summary>The order's customer (user ID).</summary>
    /// <example>customer-1</example>
    public required string CustomerId { get; init; }

    /// <summary>Where the payment is.</summary>
    /// <example>Succeeded</example>
    public required PaymentState State { get; init; }

    /// <summary>The amount, in cents of the currency.</summary>
    /// <example>5000</example>
    public required int AmountInCents { get; init; }

    /// <summary>ISO 4217.</summary>
    /// <example>EUR</example>
    public required string Currency { get; init; }

    /// <summary>When it was started (checkout), UTC.</summary>
    /// <example>2026-12-11T09:01:00+00:00</example>
    public required DateTimeOffset StartedAt { get; init; }
}
