using Microsoft.Extensions.Logging;

namespace Moderato.Mail;

internal static partial class Log
{
    [LoggerMessage(1, LogLevel.Warning, "Mail {Template} was too late (latest send time {Latest}) and is dropped")]
    public static partial void MailTooLate(this ILogger logger, string template, DateTimeOffset latest);

    [LoggerMessage(2, LogLevel.Warning, "Mail {Template} was not sent by provider {Provider}: {Failure}")]
    public static partial void MailFailed(this ILogger logger, string template, string provider, string failure);
}
