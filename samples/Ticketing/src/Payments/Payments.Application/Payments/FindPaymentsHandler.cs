using Moderato.Contracts;
using Payments.Application.Contracts.Payments;

namespace Payments.Application.Payments;

/// <summary>FindPayments: a page of the tenant's payments for the back office.</summary>
/// <param name="readStore">The read store.</param>
public sealed class FindPaymentsHandler(
    IPaymentReadStore readStore
)
{
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    public Task<PagedResult<PaymentListItem>> HandleAsync(
        FindPaymentsQuery query,
        CancellationToken cancellationToken) =>
        readStore.FindAsync(query, cancellationToken);
}
