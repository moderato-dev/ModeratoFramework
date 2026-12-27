using Moderato.Domain;
using Moderato.Results;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders;

public sealed class Order : AggregateRoot
{
    private readonly List<OrderLine> _lines = [];
    private List<Guid> _rejectedPayments = [];

#pragma warning disable CS8618 // EF Core binds this one and sets every mapped member (ADR-0050).
    private Order()
    {
    }
#pragma warning restore CS8618

    private Order(
        OrderId id,
        PerformanceId performanceId,
        string customerId,
        IEnumerable<OrderLine> lines,
        PriceLevel priceLevel,
        OrderState state,
        DateTimeOffset placedAt,
        DateTimeOffset expiresAt,
        AppliedDiscountCode? discountCode,
        Buyer? buyer,
        Guid? paymentId,
        DateTimeOffset? paidAt,
        CancellationReason? cancellationReason,
        DateTimeOffset? closedAt,
        IEnumerable<Guid> rejectedPayments,
        long version)
        : base(version)
    {
        Id = id;
        PerformanceId = performanceId;
        CustomerId = customerId;
        _lines.AddRange(lines);
        TicketCount = _lines.Count;
        PriceLevel = priceLevel;
        State = state;
        PlacedAt = placedAt;
        ExpiresAt = expiresAt;
        DiscountCode = discountCode;
        Buyer = buyer;
        PaymentId = paymentId;
        PaidAt = paidAt;
        CancellationReason = cancellationReason;
        ClosedAt = closedAt;
        _rejectedPayments = [.. rejectedPayments];
        TotalInCents = CalculateTotal();
    }

    public OrderId Id { get; private set; }

    public PerformanceId PerformanceId { get; private set; }

    public string CustomerId { get; private set; }

    public IReadOnlyList<OrderLine> Lines => _lines;

    public int TicketCount { get; private set; }

    public PriceLevel PriceLevel { get; private set; }

    public OrderState State { get; private set; }

    public DateTimeOffset PlacedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public AppliedDiscountCode? DiscountCode { get; private set; }

    public Buyer? Buyer { get; private set; }

    public Guid? PaymentId { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    public CancellationReason? CancellationReason { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public IReadOnlyList<Guid> RejectedPayments => _rejectedPayments;
    public int SubtotalInCents => _lines.Sum(line => line.UnitPriceInCents);
    public OrderDiscount? Discount => DiscountPolicy.Best(_lines.Count, SubtotalInCents, DiscountCode);

    public int TotalInCents { get; private set; }

    public bool IsFinal => State is OrderState.Cancelled or OrderState.Expired or OrderState.Refunded;

    public static Order Place(
        OrderId id,
        PerformanceId performanceId,
        string customerId,
        HeldSeats held,
        TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerId);
        if (held.Lines.Count == 0)
            throw new ArgumentException("An order has at least one line.", nameof(held));

        var order = new Order(
            id,
            performanceId,
            customerId,
            held.Lines,
            held.PriceLevel,
            OrderState.Pending,
            time.GetUtcNow(),
            held.HeldUntil,
            discountCode: null,
            buyer: null,
            paymentId: null,
            paidAt: null,
            cancellationReason: null,
            closedAt: null,
            rejectedPayments: [],
            version: 0);
        order.Raise(new OrderPlaced(id, performanceId, held.HeldUntil));
        return order;
    }

    public static Order FromStorage(
        OrderId id,
        PerformanceId performanceId,
        string customerId,
        IEnumerable<OrderLine> lines,
        PriceLevel priceLevel,
        OrderState state,
        DateTimeOffset placedAt,
        DateTimeOffset expiresAt,
        AppliedDiscountCode? discountCode,
        Buyer? buyer,
        Guid? paymentId,
        DateTimeOffset? paidAt,
        CancellationReason? cancellationReason,
        DateTimeOffset? closedAt,
        IEnumerable<Guid> rejectedPayments,
        long version) =>
        new(
            id,
            performanceId,
            customerId,
            lines,
            priceLevel,
            state,
            placedAt,
            expiresAt,
            discountCode,
            buyer,
            paymentId,
            paidAt,
            cancellationReason,
            closedAt,
            rejectedPayments,
            version);

    public Result<ApplyDiscountCodeRuleError> ApplyDiscountCode(DiscountCode discountCode, TimeProvider time)
    {
        var now = time.GetUtcNow();
        if (State != OrderState.Pending)
            return new OrderErrors.NotPending(State);

        if (now >= ExpiresAt)
            return new OrderErrors.HoldExpired(ExpiresAt);

        var applicable = discountCode.CheckApplicableTo(PerformanceId, now);
        if (applicable.IsFailure)
            return applicable.Failure;

        DiscountCode = new AppliedDiscountCode(discountCode.Id, discountCode.Code, discountCode.Percentage);
        TotalInCents = CalculateTotal();
        return Result.Ok();
    }

    public Result<OrderErrors.NotPending> RemoveDiscountCode()
    {
        if (State != OrderState.Pending)
            return new OrderErrors.NotPending(State);

        DiscountCode = null;
        TotalInCents = CalculateTotal();
        return Result.Ok();
    }

    public Result<CheckoutRuleError> RequestCheckout(Buyer buyer, TimeProvider time)
    {
        if (buyer == Buyer && (State == OrderState.AwaitingPayment || IsPaidWithoutPayment))
            return Result.Ok();

        if (State != OrderState.Pending)
            return new OrderErrors.NotPending(State);

        if (time.GetUtcNow() >= ExpiresAt)
            return new OrderErrors.HoldExpired(ExpiresAt);

        Buyer = buyer;
        if (TotalInCents == 0)
        {
            Pay(paymentId: null, time.GetUtcNow());
            return Result.Ok();
        }

        State = OrderState.AwaitingPayment;
        Raise(new OrderCheckoutRequested(Id, PerformanceId, TotalInCents, OrderConstants.Currency, buyer, ExpiresAt));
        return Result.Ok();
    }

    public Result<OrderErrors.NotCancellable> Cancel(CancellationReason reason, TimeProvider time)
    {
        if (State == OrderState.Cancelled)
            return Result.Ok();

        if (State is OrderState.Expired or OrderState.Refunded)
            return new OrderErrors.NotCancellable(State);

        if (State == OrderState.Paid && reason != Shared.Orders.CancellationReason.PerformanceCancelled)
            return new OrderErrors.NotCancellable(State);

        var isPaid = State == OrderState.Paid;
        var now = time.GetUtcNow();
        State = OrderState.Cancelled;
        CancellationReason = reason;
        ClosedAt = now;
        Raise(new OrderCancelled(Id, PerformanceId, reason, isPaid ? PaymentId : null, isPaid ? TotalInCents : 0, now));
        return Result.Ok();
    }

    public bool Expire(TimeProvider time)
    {
        var now = time.GetUtcNow();
        if (State is not (OrderState.Pending or OrderState.AwaitingPayment) || now < ExpiresAt)
            return false;

        State = OrderState.Expired;
        ClosedAt = now;
        Raise(new OrderExpired(Id, PerformanceId, ExpiresAt));
        return true;
    }

    public PaymentOutcome RecordPayment(Guid paymentId, int amountInCents, TimeProvider time)
    {
        if ((State == OrderState.Paid && PaymentId == paymentId) || _rejectedPayments.Contains(paymentId))
            return PaymentOutcome.Duplicate;

        if (State == OrderState.AwaitingPayment)
            Expire(time);   // a hold that lapsed before the payment arrived: no longer payable
        var now = time.GetUtcNow();
        PaymentRejectionReason? rejection = State switch
        {
            OrderState.Pending => PaymentRejectionReason.NotCheckedOut,
            OrderState.AwaitingPayment when amountInCents != TotalInCents => PaymentRejectionReason.AmountMismatch,
            OrderState.AwaitingPayment => null,
            OrderState.Paid => PaymentRejectionReason.AlreadyPaid,
            OrderState.Cancelled => PaymentRejectionReason.OrderCancelled,
            OrderState.Expired => PaymentRejectionReason.OrderExpired,
            OrderState.Refunded => PaymentRejectionReason.OrderRefunded,
            _ => throw new InvalidOperationException($"Unknown order state {State}."),
        };
        if (rejection is { } reason)
        {
            _rejectedPayments.Add(paymentId);
            Raise(new OrderPaymentRejected(Id, paymentId, amountInCents, reason, now));
            return PaymentOutcome.Rejected;
        }

        Pay(paymentId, now);
        return PaymentOutcome.Paid;
    }

    public bool RecordPaymentFailure(TimeProvider time)
    {
        if (State != OrderState.AwaitingPayment)
            return false;

        if (Expire(time))
            return true;

        return Cancel(Shared.Orders.CancellationReason.PaymentFailed, time).IsSuccess;
    }

    private void Pay(Guid? paymentId, DateTimeOffset now)
    {
        State = OrderState.Paid;
        PaymentId = paymentId;
        PaidAt = now;
        Raise(
            new OrderPaid(
                Id,
                PerformanceId,
                paymentId,
                TotalInCents,
                OrderConstants.Currency,
                [.. _lines.Select(line => line.Seat)],
                now));
        if (Discount is { Kind: DiscountKind.Code, DiscountCodeId: { } discountCodeId })
            Raise(new DiscountCodeUsed(discountCodeId, Id));
    }

    private bool IsPaidWithoutPayment => State == OrderState.Paid && PaymentId is null;

    private int CalculateTotal() => SubtotalInCents - (Discount?.AmountInCents ?? 0);
}
