using System.Threading.Channels;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>One pending wake-up at most: notifications while the relay works collapse into one extra pass, none is lost.</summary>
internal sealed class OutboxSignal : IOutboxSignal
{
    private readonly Channel<bool> _wakeUps = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Notify() => _wakeUps.Writer.TryWrite(true);

    /// <summary>Waits for a notification or <paramref name="pollingInterval"/>, whichever comes first.</summary>
    public async Task WaitAsync(TimeSpan pollingInterval, TimeProvider time, CancellationToken cancellationToken)
    {
        using var poll = new CancellationTokenSource(pollingInterval, time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(poll.Token, cancellationToken);
        try
        {
            if (await _wakeUps.Reader.WaitToReadAsync(wait.Token).ConfigureAwait(false))
            {
                _wakeUps.Reader.TryRead(out _);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The poll interval passed.
        }
    }
}
