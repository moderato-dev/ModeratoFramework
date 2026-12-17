using Payments.Domain.Payments;

namespace Payments.Application.Payments;

/// <summary>Who asks for a payment: the order's customer sees it; the back office (a permission checked by the endpoint) every payment.</summary>
/// <param name="UserId">The signed-in user.</param>
/// <param name="CanReadEveryPayment">Whether the caller may see every payment of the tenant.</param>
public sealed record PaymentAccess(string? UserId, bool CanReadEveryPayment)
{
    /// <summary>Whether the caller may know the payment exists (otherwise: 404).</summary>
    /// <param name="payment">The payment.</param>
    /// <returns><see langword="true"/> for the customer or the back office.</returns>
    public bool CanAccess(Payment payment) =>
        CanReadEveryPayment || string.Equals((payment ?? throw new ArgumentNullException(nameof(payment))).CustomerId, UserId, StringComparison.Ordinal);
}
