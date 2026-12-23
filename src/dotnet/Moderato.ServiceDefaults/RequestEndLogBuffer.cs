using Microsoft.Extensions.Diagnostics.Buffering;
using Microsoft.Extensions.Logging.Abstractions;

namespace Moderato.ServiceDefaults;

/// <summary>
/// The per-request buffer, for logs written while the request's services are disposed too (a <c>DbContext</c> logs
/// there): the per-request buffer is gone by then, so those follow the global buffer's rules, as work outside a
/// request does. Without it such a log throws, and the server ends the connection.
/// </summary>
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
