using Moderato.Contracts;
using Payments.Application.Contracts.Payments;

namespace Payments.Application.Payments;

public interface IPaymentReadStore
{
    Task<PagedResult<PaymentListItem>> FindAsync(FindPaymentsQuery query, CancellationToken cancellationToken);
}
