using Payments.Domain.Shared.Payments;
using Moderato.Results;

namespace Payments.Domain.Payments;

/// <summary>Payments in and out, whole.</summary>
public interface IPaymentRepository
{
    /// <summary>The payment, or <see langword="null"/>.</summary>
    /// <param name="paymentId">The ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The payment or <see langword="null"/>.</returns>
    Task<Payment?> GetAsync(PaymentId paymentId, CancellationToken cancellationToken);

    /// <summary>The order's payment (there is at most one), or <see langword="null"/>.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The payment or <see langword="null"/>.</returns>
    Task<Payment?> FindByOrderAsync(OrderId orderId, CancellationToken cancellationToken);

    /// <summary>Stores a new or changed payment, guarded by its version.</summary>
    /// <param name="payment">The payment.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(Payment payment, CancellationToken cancellationToken);
}
