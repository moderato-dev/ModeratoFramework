using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.DiscountCodes.Events;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes.EventHandlers;

public sealed class RedeemDiscountCodeForOrder(
    IDiscountCodeRepository discountCodes
) : IIntegrationEventHandler<DiscountCodeUsedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        DiscountCodeUsedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var discountCode = await discountCodes.GetAsync(integrationEvent.DiscountCodeId, cancellationToken);
        if (discountCode is null)
            return MessageOutcome.From(new DiscountCodeErrors.NotFound(integrationEvent.DiscountCodeId));

        if (!discountCode.Redeem(integrationEvent.OrderId))
            return MessageOutcome.Handled;

        var saved = await discountCodes.SaveAsync(discountCode, cancellationToken);

        return saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.From
        );
    }
}
