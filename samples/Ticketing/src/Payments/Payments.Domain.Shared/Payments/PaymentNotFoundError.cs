using Moderato.Results;

namespace Payments.Domain.Shared.Payments;

/// <summary>No such payment for the caller (404: another customer's or tenant's payment does not exist either).</summary>
public sealed record PaymentNotFoundError() : DomainError("payments.not-found");
