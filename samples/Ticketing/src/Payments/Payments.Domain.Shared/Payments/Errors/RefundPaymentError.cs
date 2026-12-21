using Moderato.Results;

namespace Payments.Domain.Shared.Payments.Errors;

public union RefundPaymentError(PaymentErrors.NotFound, PaymentErrors.NotRefundable, ConcurrencyConflictError);
