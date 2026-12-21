using Moderato.Domain;
using Moderato.Results;
using Payments.Domain.Payments.Events;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Domain.Payments;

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

    public PaymentId Id { get; private set; }

    public OrderId OrderId { get; private set; }

    public string CustomerId { get; private set; }

    public int AmountInCents { get; private set; }

    public string Currency { get; private set; }

    public PaymentState State { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public string? ProviderReference { get; private set; }

    public Uri? RedirectUrl { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsRefundRequested { get; private set; }

    public string? RefundReason { get; private set; }

    public string? RefundReference { get; private set; }

    public DateTimeOffset? RefundedAt { get; private set; }

    public IReadOnlyList<string> ProviderEvents => _providerEvents;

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

    public bool AttachSession(PaymentSession session)
    {
        if (State != PaymentState.Pending || ProviderReference is not null)
            return false;

        ProviderReference = session.Reference;
        RedirectUrl = session.RedirectUrl;
        return true;
    }

    public bool Succeed(string providerEventId, TimeProvider time)
    {
        if (!Applies(providerEventId) || State is not (PaymentState.Pending or PaymentState.Cancelled))
            return false;

        State = PaymentState.Succeeded;
        CompletedAt = time.GetUtcNow();
        Raise(new PaymentSucceeded(Id, OrderId, AmountInCents, Currency, CompletedAt.Value));
        return true;
    }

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

    public bool Cancel(TimeProvider time)
    {
        if (State != PaymentState.Pending)
            return false;

        State = PaymentState.Cancelled;
        CompletedAt = time.GetUtcNow();
        return true;
    }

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
