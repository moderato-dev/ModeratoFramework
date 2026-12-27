using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;
using Payments.Application.Contracts.Payments.Responses;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Queries;

/// <summary>A page of payments (HTTP <c>QUERY</c>), newest first (then ID); every filter is optional.</summary>
public sealed record FindPaymentsQuery : PageRequest, IQuery<PagedResult<PaymentListItem>>
{
    /// <summary>Only this state.</summary>
    /// <example>Succeeded</example>
    public PaymentState? State { get; init; }

    /// <summary>Only the payment of this order.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public OrderId? OrderId { get; init; }

    /// <summary>Only payments of this customer (user ID).</summary>
    /// <example>customer-1</example>
    [MaxLength(PaymentConstants.CustomerIdMaxLength)]
    public string? CustomerId { get; init; }

    /// <summary>Only payments started at or after this time.</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    public DateTimeOffset? StartedFrom { get; init; }

    /// <summary>Only payments started before this time.</summary>
    /// <example>2027-01-01T00:00:00+00:00</example>
    public DateTimeOffset? StartedBefore { get; init; }
}
