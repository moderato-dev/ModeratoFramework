using Reservations.Domain.Shared.DiscountCodes;

namespace Reservations.Domain.Orders;

/// <summary>The discount code entered on an order, as it was when it was applied.</summary>
/// <param name="DiscountCodeId">The code's ID (redeemed when the order is paid with this code as its discount).</param>
/// <param name="Code">The code.</param>
/// <param name="Percentage">Its percentage.</param>
public sealed record AppliedDiscountCode(DiscountCodeId DiscountCodeId, string Code, int Percentage);
