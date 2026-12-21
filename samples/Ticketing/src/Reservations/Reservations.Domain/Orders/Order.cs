using Moderato.Domain;
using Moderato.Results;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Seatings;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Orders.Errors;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Domain.Orders;

/// <summary>
/// A customer's order: created by holding seats, its prices fixed at the hold. Pending → AwaitingPayment (checkout) →
/// Paid; final: Cancelled, Expired, Refunded. A discount code may change only while pending; the best single discount
/// wins. Transitions that events may repeat (cancel, expire, payment) are idempotent.
/// </summary>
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

    /// <summary>The order's ID.</summary>
    public OrderId Id { get; private set; }

    /// <summary>The performance.</summary>
    public PerformanceId PerformanceId { get; private set; }

    /// <summary>The user who placed it (its owner).</summary>
    public string CustomerId { get; private set; }

    /// <summary>One line per seat, priced at the hold.</summary>
    public IReadOnlyList<OrderLine> Lines => _lines;

    /// <summary>The number of tickets (one per line).</summary>
    public int TicketCount { get; private set; }

    /// <summary>The price level the lines were priced at.</summary>
    public PriceLevel PriceLevel { get; private set; }

    /// <summary>Where the order is.</summary>
    public OrderState State { get; private set; }

    /// <summary>When the seats were held.</summary>
    public DateTimeOffset PlacedAt { get; private set; }

    /// <summary>When the hold lapses; an unpaid order expires then.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>The discount code entered, if any (the discount itself is <see cref="Discount"/>).</summary>
    public AppliedDiscountCode? DiscountCode { get; private set; }

    /// <summary>Who pays, from checkout on.</summary>
    public Buyer? Buyer { get; private set; }

    /// <summary>The payment that paid it.</summary>
    public Guid? PaymentId { get; private set; }

    /// <summary>When it was paid.</summary>
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>Why it was cancelled.</summary>
    public CancellationReason? CancellationReason { get; private set; }

    /// <summary>When it was cancelled or expired.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>
    /// Payments that were not accepted (refunded by Payments); remembered so a redelivery is not rejected twice.
    /// </summary>
    public IReadOnlyList<Guid> RejectedPayments => _rejectedPayments;

    /// <summary>The undiscounted total.</summary>
    public int SubtotalInCents => _lines.Sum(line => line.UnitPriceInCents);

    /// <summary>The best single discount, or <see langword="null"/>.</summary>
    public OrderDiscount? Discount => DiscountPolicy.Best(_lines.Count, SubtotalInCents, DiscountCode);

    /// <summary>What the buyer pays.</summary>
    public int TotalInCents { get; private set; }

    /// <summary>Whether nothing changes any more (cancelled, expired, refunded).</summary>
    public bool IsFinal => State is OrderState.Cancelled or OrderState.Expired or OrderState.Refunded;

    /// <summary>
    /// A new pending order for the seats just held; raises <see cref="OrderPlaced"/> (its hold expiry is scheduled from
    /// it).
    /// </summary>
    /// <param name="id">The ID the seats were held for.</param>
    /// <param name="performanceId">The performance.</param>
    /// <param name="customerId">The user placing it.</param>
    /// <param name="held">The held seats, priced.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The order.</returns>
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

    /// <summary>Rebuilds a stored order without checks.</summary>
    /// <param name="id">ID.</param>
    /// <param name="performanceId">Performance.</param>
    /// <param name="customerId">Owner.</param>
    /// <param name="lines">Lines.</param>
    /// <param name="priceLevel">Level.</param>
    /// <param name="state">State.</param>
    /// <param name="placedAt">Placed.</param>
    /// <param name="expiresAt">Expiry.</param>
    /// <param name="discountCode">Code.</param>
    /// <param name="buyer">Buyer.</param>
    /// <param name="paymentId">Payment.</param>
    /// <param name="paidAt">Paid.</param>
    /// <param name="cancellationReason">Cancel reason.</param>
    /// <param name="closedAt">Closed.</param>
    /// <param name="rejectedPayments">Rejected payments.</param>
    /// <param name="version">Stored version.</param>
    /// <returns>The order.</returns>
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

    /// <summary>
    /// Enters a discount code: only while pending and held; the code must apply to this performance now.
    /// </summary>
    /// <param name="discountCode">The code.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<ApplyDiscountCodeRuleError> ApplyDiscountCode(DiscountCode discountCode, TimeProvider time)
    {
        var now = time.GetUtcNow();
        if (State != OrderState.Pending)
            return (ApplyDiscountCodeRuleError)new OrderErrors.NotPending(State);

        if (now >= ExpiresAt)
            return (ApplyDiscountCodeRuleError)new OrderErrors.HoldExpired(ExpiresAt);

        var applicable = discountCode.CheckApplicableTo(PerformanceId, now);
        if (applicable.IsFailure)
            return (ApplyDiscountCodeRuleError)applicable.Error;

        DiscountCode = new AppliedDiscountCode(discountCode.Id, discountCode.Code, discountCode.Percentage);
        TotalInCents = CalculateTotal();
        return Result.Ok();
    }

    /// <summary>
    /// Removes the discount code (the group discount stays automatic): only while pending. Idempotent.
    /// </summary>
    /// <returns>Success, or why it stays.</returns>
    public Result<OrderErrors.NotPending> RemoveDiscountCode()
    {
        if (State != OrderState.Pending)
            return new OrderErrors.NotPending(State);

        DiscountCode = null;
        TotalInCents = CalculateTotal();
        return Result.Ok();
    }

    /// <summary>
    /// Fixes the amount and asks to pay: pending and still held; raises <see cref="OrderCheckoutRequested"/>. The same
    /// buyer again while awaiting payment is accepted without a new event.
    /// </summary>
    /// <param name="buyer">Who pays.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or the rule it breaks.</returns>
    public Result<CheckoutRuleError> RequestCheckout(Buyer buyer, TimeProvider time)
    {
        if (State == OrderState.AwaitingPayment && buyer == Buyer)
            return Result.Ok();

        if (State != OrderState.Pending)
            return (CheckoutRuleError)new OrderErrors.NotPending(State);

        if (time.GetUtcNow() >= ExpiresAt)
            return (CheckoutRuleError)new OrderErrors.HoldExpired(ExpiresAt);

        State = OrderState.AwaitingPayment;
        Buyer = buyer;
        Raise(new OrderCheckoutRequested(Id, PerformanceId, TotalInCents, OrderConstants.Currency, buyer, ExpiresAt));
        return Result.Ok();
    }

    /// <summary>
    /// Cancels a pending order or one awaiting payment; a paid order only when its performance is cancelled (Payments
    /// refunds). Raises <see cref="OrderCancelled"/> (its seats are released from it). Cancelling a cancelled order is
    /// accepted, without an event.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <param name="time">The clock.</param>
    /// <returns>Success, or why it cannot be cancelled.</returns>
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

    /// <summary>
    /// Expires an unpaid order whose hold has lapsed; raises <see cref="OrderExpired"/>. Anything else: nothing
    /// (idempotent).
    /// </summary>
    /// <param name="time">The clock.</param>
    /// <returns>Whether it expired now.</returns>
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

    /// <summary>
    /// Records a successful payment. Awaiting payment, in time and for the total: paid (raises <see cref="OrderPaid"/>
    /// and, when a discount code is the discount, <see cref="DiscountCodeUsed"/>). Otherwise rejected (raises
    /// <see cref="OrderPaymentRejected"/> so Payments refunds; a lapsed hold expires the order first). The same payment
    /// again: <see cref="PaymentOutcome.Duplicate"/>.
    /// </summary>
    /// <param name="paymentId">The payment.</param>
    /// <param name="amountInCents">The amount paid.</param>
    /// <param name="time">The clock.</param>
    /// <returns>What happened.</returns>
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
        return PaymentOutcome.Paid;
    }

    /// <summary>
    /// Records a failed payment: an order awaiting payment is cancelled
    /// (<see cref="Shared.Orders.CancellationReason.PaymentFailed"/>), or expires when its hold has lapsed meanwhile;
    /// its seats are released. Anything else: nothing (idempotent).
    /// </summary>
    /// <param name="time">The clock.</param>
    /// <returns>Whether the order changed.</returns>
    public bool RecordPaymentFailure(TimeProvider time)
    {
        if (State != OrderState.AwaitingPayment)
            return false;

        if (Expire(time))
            return true;

        return Cancel(Shared.Orders.CancellationReason.PaymentFailed, time).IsSuccess;
    }

    private int CalculateTotal() => SubtotalInCents - (Discount?.AmountInCents ?? 0);
}
