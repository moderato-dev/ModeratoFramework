using Moderato.Jobs.Abstractions;
using Moderato.Mail.Messaging;
using Moderato.Messaging.Abstractions;

namespace Moderato.Modules.Mail.Application;

internal sealed record SendMailArgs(string Payload);

// The queued mail is encrypted; the job gets it as it is. Redelivery of the message schedules one job (deduplicated).
internal sealed class ScheduleSendingMail(
    IJobScheduler jobs
) : IIntegrationEventHandler<MailQueuedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        MailQueuedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        ArgumentNullException.ThrowIfNull(context);
        await jobs.EnqueueAsync(
            new SendMailArgs(integrationEvent.Payload),
            JobOptions.Deduplicate(context.MessageId.ToString("N")),
            cancellationToken).ConfigureAwait(false);
        return MessageOutcome.Handled;
    }
}
