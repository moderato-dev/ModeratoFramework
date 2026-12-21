using Microsoft.Extensions.Time.Testing;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Tests;

/// <summary>Stored payments to build on: one factory per state.</summary>
internal static class StoredPayments
{
    public static readonly DateTimeOffset Now = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);
    public static readonly PaymentId Id = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-0000000000aa"));
    public static readonly OrderId OrderId = new(Guid.Parse("0193a6f2-7c41-7d2e-9b10-0000000000bb"));

    public static FakeTimeProvider Clock() => new(Now);

    public static Payment Pending(string? providerReference = "sess_1") =>
        Stored(PaymentState.Pending, providerReference);

    public static Payment Succeeded() => Stored(PaymentState.Succeeded, "sess_1", events: ["evt_paid"]);

    public static Payment Failed() => Stored(PaymentState.Failed, "sess_1", events: ["evt_failed"]);

    public static Payment Cancelled() => Stored(PaymentState.Cancelled, "sess_1");

    public static Payment RefundRequested() =>
        Stored(PaymentState.Succeeded, "sess_1", events: ["evt_paid"], isRefundRequested: true);

    public static Payment Refunded() =>
        Stored(PaymentState.Refunded, "sess_1", events: ["evt_paid"], isRefundRequested: true);

    private static Payment Stored(
        PaymentState state,
        string? providerReference,
        string[]? events = null,
        bool isRefundRequested = false) =>
        Payment.FromStorage(Id, OrderId, "customer-1", 5000, "EUR", state, Now.AddMinutes(-5), providerReference,
            providerReference is null
                ? null
                : new Uri($"https://psp.test/sessions/{providerReference}"), failureReason: null,
            completedAt: state == PaymentState.Pending
                ? null
                : Now.AddMinutes(-1), isRefundRequested, refundReason: isRefundRequested ? "Order expired" : null,
            refundReference: state == PaymentState.Refunded
                ? "re_1"
                : null, refundedAt: state == PaymentState.Refunded ? Now : null,
            providerEvents: events ?? [], version: 3);
}
