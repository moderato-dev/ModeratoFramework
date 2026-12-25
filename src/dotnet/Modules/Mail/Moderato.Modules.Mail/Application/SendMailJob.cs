using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Jobs.Abstractions;
using Moderato.Mail;
using Moderato.Modules.Mail.Infrastructure;

namespace Moderato.Modules.Mail.Application;

// Retries come from the job runtime (backoff). On the last attempt the mail is kept for the admins, still encrypted.
internal sealed class SendMailJob(
    MailDelivery delivery,
    FailedMails failed,
    IJobScheduler jobs,
    IOptions<MailOptions> options,
    TimeProvider time,
    ILogger<SendMailJob> logger
) : IJob<SendMailArgs>
{
    public static string Name => "mail.send";

    public async Task<JobOutcome> ExecuteAsync(
        SendMailArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            var result = await delivery.DeliverAsync(args.Payload, cancellationToken).ConfigureAwait(false);
            if (result.Status == MailDeliveryStatus.Throttled)
            {
                var runAt = time.GetUtcNow() + result.RetryAfter;
                await jobs.ScheduleAsync(args, runAt, JobOptions.Deduplicate(RetryKey(args, runAt)), cancellationToken)
                    .ConfigureAwait(false);
            }

            return JobOutcome.Succeeded;
        }
        catch (MailSendException exception) when (context.Attempt >= options.Value.MaxAttempts)
        {
            logger.MailGivenUp(delivery.TemplateOf(args.Payload), context.Attempt);
            await failed.AddAsync(
                delivery.TemplateOf(args.Payload),
                exception.Message,
                delivery.TenantOf(args.Payload),
                args.Payload,
                cancellationToken).ConfigureAwait(false);
            return JobOutcome.Succeeded;
        }
    }

    // The running job still holds the key of its message: a rescheduled mail needs its own.
    private static string RetryKey(SendMailArgs args, DateTimeOffset runAt)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(args.Payload)))[..24];
        return $"retry-{hash}-{runAt.ToUnixTimeSeconds()}";
    }
}

internal sealed record CleanUpFailedMailsArgs;

internal sealed class CleanUpFailedMailsJob(
    FailedMails failed,
    IOptions<MailOptions> options
) : IJob<CleanUpFailedMailsArgs>
{
    public static string Name => "mail.clean-up-failed";

    public async Task<JobOutcome> ExecuteAsync(
        CleanUpFailedMailsArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        await failed.RemoveOlderThanAsync(options.Value.FailedRetention, cancellationToken).ConfigureAwait(false);
        return JobOutcome.Succeeded;
    }
}

internal static partial class Log
{
    [LoggerMessage(1, LogLevel.Error, "Mail {Template} failed after {Attempts} attempts; it is in the failed list")]
    public static partial void MailGivenUp(this ILogger logger, string template, int attempts);
}
