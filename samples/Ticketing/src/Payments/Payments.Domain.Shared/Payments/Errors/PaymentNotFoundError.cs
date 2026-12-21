using Moderato.Results;

namespace Payments.Domain.Shared.Payments.Errors;

/// <summary>No such payment for the caller: another customer's or tenant's payment does not exist either.</summary>
public sealed record PaymentNotFoundError() : NotFoundError("payments.not-found");
