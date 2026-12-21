using Moderato.Domain;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders.Events;

/// <summary>An order was paid with a discount code as its discount: the code counts one redemption for it.</summary>
/// <param name="DiscountCodeId">The code.</param>
/// <param name="OrderId">The order.</param>
public sealed record DiscountCodeUsed(DiscountCodeId DiscountCodeId, OrderId OrderId) : IDomainEvent;
