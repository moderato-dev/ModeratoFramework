using Moderato.Results;

namespace Payments.Domain.Shared.Payments.Errors;

public static partial class PaymentErrors
{
    public sealed record InvalidMoney(MoneyProblem Reason) : InvalidError("payments.money-invalid");
    public sealed record OrderNotPayable(OrderId OrderId) : StateConflictError("payments.order-not-payable");
    public sealed record NotFound() : NotFoundError("payments.not-found");
    public sealed record NotRefundable(PaymentState State) : StateConflictError("payments.not-refundable");
}
