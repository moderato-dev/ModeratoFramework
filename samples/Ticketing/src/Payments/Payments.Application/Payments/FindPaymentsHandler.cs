using Moderato.Contracts;
using Payments.Application.Contracts.Payments.Queries;
using Payments.Application.Contracts.Payments.Responses;

namespace Payments.Application.Payments;

public sealed class FindPaymentsHandler(
    IPaymentReadStore readStore
) : IQueryHandler<FindPaymentsQuery, PagedResult<PaymentListItem>>
{
    public Task<PagedResult<PaymentListItem>> HandleAsync(
        FindPaymentsQuery query,
        CancellationToken cancellationToken) =>
        readStore.FindAsync(query, cancellationToken);
}
