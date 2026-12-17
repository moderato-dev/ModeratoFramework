using Reservations.Domain.Orders;

namespace Reservations.Application.Orders;

/// <summary>Who asks for an order: its owner sees and changes it; the back office (a permission checked by the endpoint) every order.</summary>
/// <param name="UserId">The signed-in user.</param>
/// <param name="CanAccessEveryOrder">Whether the caller may see every order of the tenant.</param>
public sealed record OrderAccess(string? UserId, bool CanAccessEveryOrder)
{
    /// <summary>Whether the caller may know the order exists (otherwise: 404).</summary>
    /// <param name="order">The order.</param>
    /// <returns><see langword="true"/> for the owner or the back office.</returns>
    public bool CanAccess(Order order) => CanAccessEveryOrder || string.Equals((order ?? throw new ArgumentNullException(nameof(order))).CustomerId, UserId, StringComparison.Ordinal);
}
