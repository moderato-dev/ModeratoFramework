namespace Moderato.Jobs.Abstractions;

/// <summary>
/// Thrown by a job when retrying cannot help (the thing it works on is gone, the input is invalid): the job is dead at once,
/// with this message as its error. Any other exception fails the attempt and is retried.
/// </summary>
public sealed class PermanentJobFailureException : Exception
{
    /// <summary>Creates the failure.</summary>
    public PermanentJobFailureException()
    {
    }

    /// <summary>Creates the failure.</summary>
    /// <param name="message">Why the job cannot succeed; no personal data.</param>
    public PermanentJobFailureException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the failure.</summary>
    /// <param name="message">Why the job cannot succeed; no personal data.</param>
    /// <param name="innerException">The cause.</param>
    public PermanentJobFailureException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
