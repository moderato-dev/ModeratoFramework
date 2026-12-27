using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Shared.Orders.Errors;
using ReservationsOrderState = Reservations.Domain.Shared.Orders.OrderState;

namespace Payments.Application.Payments.EventHandlers;

public sealed class StartPaymentForCheckout(
    IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>> payableOrders,
    IPaymentRepository payments,
    TimeProvider time
) : IIntegrationEventHandler<OrderCheckoutRequestedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        OrderCheckoutRequestedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var orderId = new OrderId(integrationEvent.OrderId.Value);
        if (await payments.FindByOrderAsync(orderId, cancellationToken) is not null)
            return MessageOutcome.Handled;

        var payable = await payableOrders.HandleAsync(
            new GetPayableOrderQuery(integrationEvent.OrderId),
            cancellationToken);
        if (payable.IsFailure || !Matches(payable.Value, integrationEvent))
            return MessageOutcome.From(new PaymentErrors.OrderNotPayable(orderId));

        var amount = Money.Create(payable.Value.AmountInCents, payable.Value.Currency);
        if (amount.IsFailure)
            return MessageOutcome.From(amount.Error);

        var payment = Payment.Start(orderId, payable.Value.CustomerId, amount.Value, time);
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
