using Moderato.Results;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments;

public interface IPaymentRepository
{
    Task<Payment?> GetAsync(PaymentId paymentId, CancellationToken cancellationToken);
    Task<Payment?> FindByOrderAsync(OrderId orderId, CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(Payment payment, CancellationToken cancellationToken);
}
