using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

public sealed class RecordProviderNotificationHandler(
    IPaymentRepository payments,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<ProviderNotification, Result<NotificationOutcome, ConcurrencyConflictError>>
{
    public async Task<Result<NotificationOutcome, ConcurrencyConflictError>> HandleAsync(
        ProviderNotification command,
        CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(command.PaymentId, cancellationToken);
        if (payment is null)
            return NotificationOutcome.UnknownPayment;

        if (payment.ProviderEvents.Contains(command.EventId))
            return NotificationOutcome.Duplicate;

        var isChanged = command.Kind == ProviderNotificationKind.Succeeded
            ? payment.Succeed(command.EventId, time)
            : payment.Fail(command.EventId, string.IsNullOrWhiteSpace(command.Reason)
                ? "failed"
                : command.Reason, time);
        using var audit = audits.Begin("audit.payments.notification-received");

        // also when ignored: the event ID is recorded
        var saved = await payments.SaveAsync(payment, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return isChanged ? NotificationOutcome.Applied : NotificationOutcome.Ignored;
    }
}
