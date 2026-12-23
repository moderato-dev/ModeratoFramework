using Microsoft.Extensions.Diagnostics.Buffering;
using Microsoft.Extensions.Logging.Abstractions;

namespace Moderato.ServiceDefaults;

// A DbContext logs while the request's services are disposed: the per-request buffer is gone then, and the log would
// throw and end the connection.
internal sealed class RequestEndLogBuffer(
    PerRequestLogBuffer request,
    GlobalLogBuffer global
) : LogBuffer
{
    public override void Flush() => request.Flush();

    public override bool TryEnqueue<TState>(IBufferedLogger bufferedLogger, in LogEntry<TState> logEntry)
    {
        try
        {
            return request.TryEnqueue(bufferedLogger, in logEntry);
        }
        catch (ObjectDisposedException)
        {
            // A disposed service scope can't be recognised in another way.
            return global.TryEnqueue(bufferedLogger, in logEntry);
        }
    }
}
