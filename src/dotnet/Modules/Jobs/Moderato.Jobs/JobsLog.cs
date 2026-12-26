using Microsoft.Extensions.Logging;

namespace Moderato.Jobs;

internal static partial class JobsLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Job {JobName} {JobId} attempt {Attempt} succeeded")]
    public static partial void Succeeded(ILogger logger, string jobName, string jobId, int attempt);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Job {JobName} {JobId} attempt {Attempt} failed; retrying in {RetryDelay}")]
    public static partial void Retrying(
        ILogger logger,
        Exception exception,
        string jobName,
        string jobId,
        int attempt,
        TimeSpan retryDelay);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Error,
        Message = "Job {JobName} {JobId} is dead after attempt {Attempt}")]
    public static partial void Dead(ILogger logger, Exception exception, string jobName, string jobId, int attempt);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Information,
        Message = "Job {JobName} {JobId} attempt {Attempt} was interrupted by shutdown; it runs again")]
    public static partial void Interrupted(ILogger logger, string jobName, string jobId, int attempt);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Error,
        Message = "Job {JobName} {JobId} is dead: no job is registered with this name")]
    public static partial void UnknownJob(ILogger logger, string jobName, string jobId);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Error,
        Message = "Job {JobName} {JobId} is dead: its arguments or context cannot be read")]
    public static partial void Unreadable(ILogger logger, Exception exception, string jobName, string jobId);

    [LoggerMessage(
        EventId = 7,
        Level = LogLevel.Error,
        Message = "Recurring job {RecurringId} could not enqueue its occurrence for tenant {TenantSlug} ({TenantId})")]
    public static partial void OccurrenceFailed(
        ILogger logger,
        Exception exception,
        string recurringId,
        string tenantSlug,
        Guid tenantId);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Warning,
        Message = "Recurring job {RecurringId} skipped an occurrence: no job is registered with the name {JobName}")]
    public static partial void OccurrenceOfUnknownJob(ILogger logger, string recurringId, string jobName);

    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Warning,
        Message = "Job {JobName} {JobId} attempt {Attempt} returned {Outcome}; retrying in {RetryDelay}")]
    public static partial void RetryRequested(
        ILogger logger,
        string jobName,
        string jobId,
        int attempt,
        string outcome,
        TimeSpan retryDelay);

    [LoggerMessage(
        EventId = 11,
        Level = LogLevel.Error,
        Message = "Job {JobName} {JobId} is dead after attempt {Attempt}: it returned {Outcome}")]
    public static partial void DeadByOutcome(ILogger logger, string jobName, string jobId, int attempt, string outcome);

    [LoggerMessage(
        EventId = 12,
        Level = LogLevel.Debug,
        Message = "Job {JobName} {JobId} waits: its tenant is suspended")]
    public static partial void Postponed(ILogger logger, string jobName, string jobId);

    [LoggerMessage(
        EventId = 13,
        Level = LogLevel.Warning,
        Message = "Job {JobName} {JobId} waits: whether it may run could not be checked")]
    public static partial void GateFailed(ILogger logger, Exception exception, string jobName, string jobId);

    [LoggerMessage(
        EventId = 9,
        Level = LogLevel.Information,
        Message = "Recurring job {RecurringId} removed: no longer declared")]
    public static partial void RecurringJobRemoved(ILogger logger, string recurringId);
}
