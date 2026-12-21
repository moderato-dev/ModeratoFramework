using Moderato.Contracts;
using Payments.Application.Contracts.Payments;

namespace Payments.Application.Payments;

public sealed class FindPaymentsHandler(
    IPaymentReadStore readStore
)
{
    public Task<PagedResult<PaymentListItem>> HandleAsync(
        FindPaymentsQuery query,
        CancellationToken cancellationToken) =>
        readStore.FindAsync(query, cancellationToken);
}
