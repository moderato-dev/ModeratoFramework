using Moderato.Messaging.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Payments.Events;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;
using Reservations.Application.Contracts.Orders;
using ReservationsOrderState = Reservations.Domain.Shared.Orders.OrderState;

namespace Payments.Application.Payments.EventHandlers;

/// <summary>
/// Reservations' checkout → a pending payment for the order (its PSP session is opened from
/// <see cref="PaymentStarted"/>). One payment per order: a payment that exists already ends it (a redelivery, or a
/// checkout repeated by the buyer). The order is verified through <see cref="IPayableOrders"/>: it must await payment
/// with the checkout's amount and currency, else the message is rejected.
/// </summary>
/// <param name="orders">Reservations' payable orders (read-only, same tenant).</param>
/// <param name="payments">The payments.</param>
/// <param name="time">The clock.</param>
public sealed class StartPaymentForCheckout(
    IPayableOrders orders,
    IPaymentRepository payments,
    TimeProvider time
) : IIntegrationEventHandler<OrderCheckoutRequestedIntegrationEvent>
{
    /// <inheritdoc />
    public async Task<MessageOutcome> HandleAsync(
        OrderCheckoutRequestedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var orderId = new OrderId(integrationEvent.OrderId.Value);
        if (await payments.FindByOrderAsync(orderId, cancellationToken) is not null)
            return MessageOutcome.Handled;

        var payable = await orders.GetAsync(integrationEvent.OrderId, cancellationToken);
        if (payable.IsFailure || !Matches(payable.Value, integrationEvent))
            return MessageOutcome.From(new PaymentErrors.OrderNotPayable(orderId));

        var payment = Payment.Start(
            orderId,
            payable.Value.CustomerId,
            payable.Value.AmountInCents,
            payable.Value.Currency,
            time);
        var saved = await payments.SaveAsync(payment, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }

    private static bool Matches(PayableOrder order, OrderCheckoutRequestedIntegrationEvent checkout) =>
        order.State == ReservationsOrderState.AwaitingPayment
        && order.AmountInCents == checkout.AmountInCents
        && string.Equals(order.Currency, checkout.Currency, StringComparison.Ordinal);
}
