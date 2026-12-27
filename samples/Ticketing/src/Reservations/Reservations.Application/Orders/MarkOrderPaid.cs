using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders.Errors;

namespace Reservations.Application.Orders;

public sealed class MarkOrderPaid(
    IOrderRepository orders,
    TimeProvider time
) : ICommandHandler<SucceededPayment, MessageOutcome>
{
    public async Task<MessageOutcome> HandleAsync(
        SucceededPayment command,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetAsync(command.OrderId, cancellationToken);
        if (order is null)
            return MessageOutcome.From(new OrderErrors.NotFound(command.OrderId));

        if (order.RecordPayment(command.PaymentId, command.AmountInCents, time) == PaymentOutcome.Duplicate)
            return MessageOutcome.Handled;

        var saved = await orders.SaveAsync(order, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
