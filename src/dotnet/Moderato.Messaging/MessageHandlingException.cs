namespace Moderato.Messaging;

/// <summary>
/// A delivery that did not succeed and must be retried by the transport (redelivery with backoff), e.g. a handler that kept returning
/// <c>MessageOutcome.Retry</c>. Transports treat it like any other exception.
/// </summary>
public sealed class MessageHandlingException : Exception
{
    /// <summary>Creates the exception.</summary>
    public MessageHandlingException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What failed.</param>
    public MessageHandlingException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="innerException">The cause.</param>
    public MessageHandlingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
