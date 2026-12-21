using Moderato.Messaging.Abstractions;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes.EventHandlers;

/// <summary>
/// An order was paid with a discount code as its discount: the code counts the redemption, once per order. An unknown
/// code is rejected.
/// </summary>
/// <param name="discountCodes">The discount codes.</param>
public sealed class RedeemDiscountCodeForOrder(
    IDiscountCodeRepository discountCodes
) : IIntegrationEventHandler<DiscountCodeUsedIntegrationEvent>
{
    /// <inheritdoc />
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
