using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;
using Moderato.Modules.Identity.Contracts.Events;
using Reservations.Application.Orders.Jobs;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Orders.EventHandlers;

public sealed class CancelOrdersOfCustomerWithoutRoles(
    IOrderRepository orders,
    IJobScheduler jobs
) : IIntegrationEventHandler<AppUserRolesChangedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        AppUserRolesChangedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (integrationEvent.Roles.Count > 0)
            return MessageOutcome.Handled;

        var customerId = integrationEvent.AppUserId.ToString();
        foreach (var orderId in await orders.ListUnpaidAsync(customerId, cancellationToken))
            await jobs.EnqueueAsync(new CancelOrderArgs(orderId, CancellationReason.AccessLost),
                JobOptions.Deduplicate($"cancel-order-access-lost:{orderId}"), cancellationToken);

        return MessageOutcome.Handled;
    }
}
