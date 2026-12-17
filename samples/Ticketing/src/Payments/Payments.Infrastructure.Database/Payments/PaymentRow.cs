using System.Text.Json;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.Database.Payments;

/// <summary>Storage row of a payment (<c>payments.Payments</c>); the applied PSP notifications are JSON.</summary>
internal sealed class PaymentRow
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public PaymentId Id { get; set; }

    public OrderId OrderId { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public int AmountInCents { get; set; }

    public string Currency { get; set; } = string.Empty;

    public PaymentState State { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public string? ProviderReference { get; set; }

    public string? RedirectUrl { get; set; }

    public string? FailureReason { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public bool IsRefundRequested { get; set; }

    public string? RefundReason { get; set; }

    public string? RefundReference { get; set; }

    public DateTimeOffset? RefundedAt { get; set; }

    public string ProviderEvents { get; set; } = "[]";

    public long Version { get; set; }

    public Payment ToDomain() => Payment.FromStorage(
        Id, OrderId, CustomerId, AmountInCents, Currency, State, StartedAt, ProviderReference,
        RedirectUrl is null ? null : new Uri(RedirectUrl, UriKind.Absolute), FailureReason, CompletedAt, IsRefundRequested, RefundReason,
        RefundReference, RefundedAt, JsonSerializer.Deserialize<List<string>>(ProviderEvents, Options) ?? [], Version);

    public void ApplyFrom(Payment payment)
    {
        OrderId = payment.OrderId;
        CustomerId = payment.CustomerId;
        AmountInCents = payment.AmountInCents;
        Currency = payment.Currency;
        State = payment.State;
        StartedAt = payment.StartedAt;
        ProviderReference = payment.ProviderReference;
        RedirectUrl = payment.RedirectUrl?.AbsoluteUri;
        FailureReason = payment.FailureReason;
        CompletedAt = payment.CompletedAt;
        IsRefundRequested = payment.IsRefundRequested;
        RefundReason = payment.RefundReason;
        RefundReference = payment.RefundReference;
        RefundedAt = payment.RefundedAt;
        ProviderEvents = JsonSerializer.Serialize(payment.ProviderEvents, Options);
    }
}
