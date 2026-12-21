using Moderato.Domain;
using Moderato.Results;
using Payments.Domain.Payments.Events;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Domain.Payments;

/// <summary>
/// The payment of one order: the amount fixed at checkout, paid at the PSP in a session. Pending → Succeeded | Failed |
/// Cancelled; Succeeded → Refunded. The PSP's word on money wins: a success reported after a cancellation (the buyer
/// paid while it was being cancelled) still succeeds, and the order then rejects it for a refund. Every transition is
/// idempotent: a repeated one changes nothing and raises nothing; a notification is applied once per PSP event ID.
/// </summary>
public sealed class Payment : AggregateRoot
{
    private List<string> _providerEvents = [];

#pragma warning disable CS8618 // EF Core binds this one and sets every mapped member (ADR-0050).
    private Payment()
    {
    }
#pragma warning restore CS8618

    private Payment(
        PaymentId id,
        OrderId orderId,
        string customerId,
        int amountInCents,
        string currency,
        PaymentState state,
        DateTimeOffset startedAt,
        string? providerReference,
        Uri? redirectUrl,
        string? failureReason,
        DateTimeOffset? completedAt,
        bool isRefundRequested,
        string? refundReason,
        string? refundReference,
        DateTimeOffset? refundedAt,
        IEnumerable<string> providerEvents,
        long version)
        : base(version)
    {
        Id = id;
        OrderId = orderId;
        CustomerId = customerId;
        AmountInCents = amountInCents;
        Currency = currency;
        State = state;
        StartedAt = startedAt;
        ProviderReference = providerReference;
        RedirectUrl = redirectUrl;
        FailureReason = failureReason;
        CompletedAt = completedAt;
        IsRefundRequested = isRefundRequested;
        RefundReason = refundReason;
        RefundReference = refundReference;
        RefundedAt = refundedAt;
        _providerEvents = [.. providerEvents];
    }

    /// <summary>The ID (also the PSP's idempotency key).</summary>
    public PaymentId Id { get; private set; }

    /// <summary>The order paid for.</summary>
    public OrderId OrderId { get; private set; }

    /// <summary>The order's customer (user ID): they may see the payment.</summary>
    public string CustomerId { get; private set; }

    /// <summary>The amount, in cents of <see cref="Currency"/>.</summary>
    public int AmountInCents { get; private set; }

    /// <summary>ISO 4217.</summary>
    public string Currency { get; private set; }

    /// <summary>Where the payment is.</summary>
    public PaymentState State { get; private set; }

    /// <summary>When it was started (checkout), UTC.</summary>
    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>The PSP's reference of the session, once opened.</summary>
    public string? ProviderReference { get; private set; }

    /// <summary>The PSP's payment page, once the session is open.</summary>
    public Uri? RedirectUrl { get; private set; }

    /// <summary>The PSP's reason, when it failed.</summary>
    public string? FailureReason { get; private set; }

    /// <summary>When it succeeded, failed or was cancelled, UTC.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Whether a refund was asked for (the PSP pays it back next).</summary>
    public bool IsRefundRequested { get; private set; }

    /// <summary>Why it is refunded.</summary>
    public string? RefundReason { get; private set; }

    /// <summary>The PSP's reference of the refund.</summary>
    public string? RefundReference { get; private set; }

    /// <summary>When it was refunded, UTC.</summary>
    public DateTimeOffset? RefundedAt { get; private set; }

    /// <summary>The PSP notifications applied (their event IDs).</summary>
    public IReadOnlyList<string> ProviderEvents => _providerEvents;

    /// <summary>
    /// A pending payment for an order awaiting payment; raises <see cref="PaymentStarted"/> (the session is opened from
    /// it).
    /// </summary>
    /// <param name="orderId">The order.</param>
    /// <param name="customerId">The order's customer.</param>
    /// <param name="amountInCents">The amount, positive.</param>
    /// <param name="currency">ISO 4217.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The payment.</returns>
    public static Payment Start(
        OrderId orderId,
        string customerId,
        int amountInCents,
        string currency,
        TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountInCents);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        var payment = new Payment(
            PaymentId.New(time),
            orderId,
            customerId,
            amountInCents,
            currency,
            PaymentState.Pending,
            time.GetUtcNow(),
            providerReference: null,
            redirectUrl: null,
            failureReason: null,
            completedAt: null,
            isRefundRequested: false,
            refundReason: null,
            refundReference: null,
            refundedAt: null,
            providerEvents: [],
            version: 0);
        payment.Raise(new PaymentStarted(payment.Id, orderId));
        return payment;
    }

    /// <summary>Rebuilds a stored payment without checks.</summary>
    /// <param name="id">ID.</param>
    /// <param name="orderId">Order.</param>
    /// <param name="customerId">Customer.</param>
    /// <param name="amountInCents">Amount.</param>
    /// <param name="currency">Currency.</param>
    /// <param name="state">State.</param>
    /// <param name="startedAt">Started.</param>
    /// <param name="providerReference">Session reference.</param>
    /// <param name="redirectUrl">Payment page.</param>
    /// <param name="failureReason">Failure reason.</param>
    /// <param name="completedAt">Completed.</param>
    /// <param name="isRefundRequested">Refund asked.</param>
    /// <param name="refundReason">Refund reason.</param>
    /// <param name="refundReference">Refund reference.</param>
    /// <param name="refundedAt">Refunded.</param>
    /// <param name="providerEvents">Applied notifications.</param>
    /// <param name="version">Stored version.</param>
    /// <returns>The payment.</returns>
    public static Payment FromStorage(
        PaymentId id,
        OrderId orderId,
        string customerId,
        int amountInCents,
        string currency,
        PaymentState state,
        DateTimeOffset startedAt,
        string? providerReference,
        Uri? redirectUrl,
        string? failureReason,
        DateTimeOffset? completedAt,
        bool isRefundRequested,
        string? refundReason,
        string? refundReference,
        DateTimeOffset? refundedAt,
        IEnumerable<string> providerEvents,
        long version) =>
        new(
            id,
            orderId,
            customerId,
            amountInCents,
            currency,
            state,
            startedAt,
            providerReference,
            redirectUrl,
            failureReason,
            completedAt,
            isRefundRequested,
            refundReason,
            refundReference,
            refundedAt,
            providerEvents,
            version);

    /// <summary>Records the PSP's session; only while pending and once.</summary>
    /// <param name="session">The session.</param>
    /// <returns>Whether it was recorded now.</returns>
    public bool AttachSession(PaymentSession session)
    {
        if (State != PaymentState.Pending || ProviderReference is not null)
            return false;

        ProviderReference = session.Reference;
        RedirectUrl = session.RedirectUrl;
        return true;
    }

    /// <summary>
    /// The PSP reports the money received: Succeeded (from Pending, or Cancelled: the PSP's word wins); raises
    /// <see cref="PaymentSucceeded"/>.
    /// </summary>
    /// <param name="providerEventId">The notification's event ID.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Whether anything changed (a repeated notification or a payment past success: no).</returns>
    public bool Succeed(string providerEventId, TimeProvider time)
    {
        if (!Applies(providerEventId) || State is not (PaymentState.Pending or PaymentState.Cancelled))
            return false;

        State = PaymentState.Succeeded;
        CompletedAt = time.GetUtcNow();
        Raise(new PaymentSucceeded(Id, OrderId, AmountInCents, Currency, CompletedAt.Value));
        return true;
    }

    /// <summary>
    /// The PSP reports the payment failed: Failed (from Pending only); raises <see cref="PaymentFailed"/>.
    /// </summary>
    /// <param name="providerEventId">The notification's event ID.</param>
    /// <param name="reason">The PSP's reason.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Whether anything changed.</returns>
    public bool Fail(string providerEventId, string reason, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (!Applies(providerEventId) || State != PaymentState.Pending)
            return false;

        State = PaymentState.Failed;
        FailureReason = reason.Length > PaymentConstants.ReasonMaxLength
            ? reason[..PaymentConstants.ReasonMaxLength]
            : reason;
        CompletedAt = time.GetUtcNow();
        Raise(new PaymentFailed(Id, OrderId, FailureReason, CompletedAt.Value));
        return true;
    }

    /// <summary>The session was cancelled at the PSP (or never opened): Cancelled, from Pending only.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>Whether anything changed.</returns>
    public bool Cancel(TimeProvider time)
    {
        if (State != PaymentState.Pending)
            return false;

        State = PaymentState.Cancelled;
        CompletedAt = time.GetUtcNow();
        return true;
    }

    /// <summary>
    /// Asks for the whole amount back; raises <see cref="RefundRequested"/> once. Asking again, or after the refund, is
    /// accepted.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>Success, or <see cref="PaymentErrors.NotRefundable"/> when it never succeeded.</returns>
    public Result<PaymentErrors.NotRefundable> RequestRefund(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (State == PaymentState.Refunded || (State == PaymentState.Succeeded && IsRefundRequested))
            return Result.Ok();

        if (State != PaymentState.Succeeded)
            return new PaymentErrors.NotRefundable(State);

        IsRefundRequested = true;
        RefundReason = reason.Length > PaymentConstants.ReasonMaxLength
            ? reason[..PaymentConstants.ReasonMaxLength]
            : reason;
        Raise(new RefundRequested(Id, OrderId, RefundReason));
        return Result.Ok();
    }

    /// <summary>The PSP paid the refund: Refunded; raises <see cref="PaymentRefunded"/> once.</summary>
    /// <param name="refundReference">The PSP's reference of the refund.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Whether anything changed.</returns>
    public bool CompleteRefund(string refundReference, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundReference);
        if (State != PaymentState.Succeeded || !IsRefundRequested)
            return false;

        State = PaymentState.Refunded;
        RefundReference = refundReference;
        RefundedAt = time.GetUtcNow();
        Raise(new PaymentRefunded(Id, OrderId, AmountInCents, Currency, RefundedAt.Value));
        return true;
    }

    private bool Applies(string providerEventId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerEventId);
        if (_providerEvents.Contains(providerEventId))
            return false;

        _providerEvents.Add(providerEventId);
        return true;
    }
}
