using Moderato.Results;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

/// <summary>
/// RecordProviderNotification (the PSP's webhook, authentic and in the payment's tenant): the payment succeeds or
/// fails, once per notification (event ID); Reservations hears of it from the events.
/// </summary>
/// <param name="payments">The payments.</param>
/// <param name="time">The clock.</param>
public sealed class RecordProviderNotificationHandler(
    IPaymentRepository payments,
    TimeProvider time
)
{
    /// <summary>Applies the notification.</summary>
    /// <param name="notification">The authentic notification.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>What it did, or a conflict (the PSP retries).</returns>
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
            return saved.Error;

        return isChanged ? NotificationOutcome.Applied : NotificationOutcome.Ignored;
    }
}
