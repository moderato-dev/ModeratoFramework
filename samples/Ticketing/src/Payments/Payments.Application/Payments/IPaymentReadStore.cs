using Moderato.Contracts;
using Payments.Application.Contracts.Payments.Queries;
using Payments.Application.Contracts.Payments.Responses;

namespace Payments.Application.Payments;

public interface IPaymentReadStore
{
    Task<PagedResult<PaymentListItem>> FindAsync(FindPaymentsQuery query, CancellationToken cancellationToken);
}
