using Moderato.Results;

namespace Payments.Domain.Shared.Payments;

/// <summary>Why RefundPayment fails.</summary>
public union RefundPaymentError(PaymentNotFoundError, PaymentNotRefundableError, ConcurrencyConflictError);
