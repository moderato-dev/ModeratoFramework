using Moderato.Results;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

public sealed class RecordProviderNotificationHandler(
    IPaymentRepository payments,
    TimeProvider time
)
{
    public async Task<Result<NotificationOutcome, ConcurrencyConflictError>> HandleAsync(
        ProviderNotification notification,
        CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(notification.PaymentId, cancellationToken);
        if (payment is null)
            return NotificationOutcome.UnknownPayment;

        if (payment.ProviderEvents.Contains(notification.EventId))
            return NotificationOutcome.Duplicate;

        var isChanged = notification.Kind == ProviderNotificationKind.Succeeded
            ? payment.Succeed(notification.EventId, time)
            : payment.Fail(notification.EventId, string.IsNullOrWhiteSpace(notification.Reason)
                ? "failed"
                : notification.Reason, time);
        // also when ignored: the event ID is recorded
        var saved = await payments.SaveAsync(payment, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return isChanged ? NotificationOutcome.Applied : NotificationOutcome.Ignored;
    }
}
