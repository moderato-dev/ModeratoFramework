using Microsoft.Extensions.Logging;

namespace Moderato.Messaging;

internal static partial class Log
{
    [LoggerMessage(
        1,
        LogLevel.Warning,
        "Sending a batch of {Count} messages of module {Module} failed; each is retried with backoff")]
    public static partial void BatchSendFailed(this ILogger logger, Exception exception, int count, string module);

    [LoggerMessage(
        2,
        LogLevel.Warning,
        "Message {MessageId} ({MessageType}) of module {Module} failed attempt {Attempt}, retry at {RetryAt}: {Error}")]
    public static partial void MessageSendFailed(
        this ILogger logger,
        Guid messageId,
        string messageType,
        string module,
        int attempt,
        DateTimeOffset retryAt,
        string error);

    [LoggerMessage(
        3,
        LogLevel.Error,
        "Message {MessageId} ({MessageType}) of module {Module} dead-lettered after {Attempt} attempts: {Error}")]
    public static partial void MessageDeadLettered(
        this ILogger logger,
        Guid messageId,
        string messageType,
        string module,
        int attempt,
        string error);

    [LoggerMessage(
        4,
        LogLevel.Error,
        "Relaying the outbox of module {Module} failed; leased messages are sent again when their lease expires")]
    public static partial void RelayFailed(this ILogger logger, Exception exception, string module);

    [LoggerMessage(5, LogLevel.Debug, "Relayed {Count} messages of module {Module}")]
    public static partial void Relayed(this ILogger logger, int count, string module);

    [LoggerMessage(
        6,
        LogLevel.Warning,
        "Subscription {Subscription} asked to retry message {MessageId} (run {Attempt} of {MaxAttempts}): {Error}")]
    public static partial void HandlerRetrying(
        this ILogger logger,
        string subscription,
        Guid messageId,
        int attempt,
        int maxAttempts,
        string error);

    [LoggerMessage(
        7,
        LogLevel.Warning,
        "Subscription {Subscription} rejected message {MessageId} ({MessageType}); it is dead-lettered: {Reason}")]
    public static partial void MessageRejected(
        this ILogger logger,
        string subscription,
        Guid messageId,
        string messageType,
        string reason);

    [LoggerMessage(
        8,
        LogLevel.Warning,
        "No handler for message {MessageId} ({MessageType}) on subscription {Subscription}; it is dead-lettered")]
    public static partial void NoHandler(this ILogger logger, Guid messageId, string messageType, string subscription);

    [LoggerMessage(9, LogLevel.Debug, "Message {MessageId} is a duplicate for subscription {Subscription}; skipped")]
    public static partial void Duplicate(this ILogger logger, Guid messageId, string subscription);

    [LoggerMessage(10, LogLevel.Error, "The outbox relay loop failed; it continues after the polling interval")]
    public static partial void RelayLoopFailed(this ILogger logger, Exception exception);

    [LoggerMessage(11, LogLevel.Debug, "{Count} messages of module {Module} wait: their tenant is suspended")]
    public static partial void Postponed(this ILogger logger, int count, string module);
}
