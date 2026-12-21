using Moderato.Messaging.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class CancelOrderAfterFailedPayment(
    IOrderRepository orders,
    TimeProvider time
)
{
    public async Task<MessageOutcome> HandleAsync(FailedPayment payment, CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(payment.OrderId, cancellationToken);
        if (order is null)
            return MessageOutcome.From(new OrderErrors.NotFound(payment.OrderId));

        if (!order.RecordPaymentFailure(time))
            return MessageOutcome.Handled;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
