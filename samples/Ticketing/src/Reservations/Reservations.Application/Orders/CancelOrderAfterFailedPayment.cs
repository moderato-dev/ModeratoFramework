using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class CancelOrderAfterFailedPayment(
    IOrderRepository orders,
    TimeProvider time
) : ICommandHandler<FailedPayment, MessageOutcome>
{
    public async Task<MessageOutcome> HandleAsync(
        FailedPayment command,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(command.OrderId, cancellationToken);
        if (order is null)
            return MessageOutcome.From(new OrderErrors.NotFound(command.OrderId));

        if (!order.RecordPaymentFailure(time))
            return MessageOutcome.Handled;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
