using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Domain.Orders;

public sealed record AppliedDiscountCode(DiscountCodeId DiscountCodeId, string Code, int Percentage);
