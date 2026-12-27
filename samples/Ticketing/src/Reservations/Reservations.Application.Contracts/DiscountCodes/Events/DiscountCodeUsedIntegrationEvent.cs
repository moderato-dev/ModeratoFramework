using Moderato.Contracts;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.DiscountCodes.Events;

/// <summary>
/// <c>reservations.discount-code-used.v1</c>: an order was paid with the code as its discount; partition key = discount
/// code ID.
/// </summary>
/// <param name="DiscountCodeId">The code.</param>
/// <param name="OrderId">The paid order.</param>
public sealed record DiscountCodeUsedIntegrationEvent(
    DiscountCodeId DiscountCodeId,
    OrderId OrderId) : IIntegrationEvent<DiscountCodeUsedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.discount-code-used.v1";
}
