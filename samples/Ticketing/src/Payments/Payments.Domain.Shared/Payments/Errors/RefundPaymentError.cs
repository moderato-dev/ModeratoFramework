using Moderato.Results;

namespace Payments.Domain.Shared.Payments.Errors;

/// <summary>Why RefundPayment fails.</summary>
public union RefundPaymentError(PaymentErrors.NotFound, PaymentErrors.NotRefundable, ConcurrencyConflictError);
