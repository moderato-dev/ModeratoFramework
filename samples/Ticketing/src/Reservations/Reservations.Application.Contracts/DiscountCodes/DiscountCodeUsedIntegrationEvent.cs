using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;
using Moderato.Contracts;

namespace Reservations.Application.Contracts.DiscountCodes;

/// <summary><c>reservations.discount-code-used.v1</c>: an order was paid with the code as its discount; partition key = discount code ID.</summary>
/// <param name="DiscountCodeId">The code.</param>
/// <param name="OrderId">The paid order.</param>
public sealed record DiscountCodeUsedIntegrationEvent(DiscountCodeId DiscountCodeId, OrderId OrderId) : IIntegrationEvent;
