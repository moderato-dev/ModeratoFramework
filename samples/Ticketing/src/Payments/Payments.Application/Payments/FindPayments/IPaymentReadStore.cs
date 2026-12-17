using Payments.Application.Contracts.Payments;
using Moderato.Contracts;

namespace Payments.Application.Payments.FindPayments;

/// <summary>Payment lookups for the back office (implemented in the database project).</summary>
public interface IPaymentReadStore
{
    /// <summary>A page of payments, newest first, then ID.</summary>
    /// <param name="query">Filters and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<PagedResult<PaymentListItem>> FindAsync(FindPaymentsQuery query, CancellationToken cancellationToken);
}
