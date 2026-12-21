using Moderato.Domain;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Domain.Orders.Events;

public sealed record DiscountCodeUsed(DiscountCodeId DiscountCodeId, OrderId OrderId) : IDomainEvent;
