using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging;

/// <summary>
/// Runs <see cref="OutboxRelay"/> in the background: a pass right after a nudge or the polling interval, again at once
/// while passes find messages. Validates the topology on start. On stop, the batch in flight finishes (until the host's
/// shutdown timeout cancels it); unsent leases simply expire.
/// </summary>
internal sealed class OutboxRelayService(
    OutboxRelay relay,
    OutboxSignal signal,
    MessagingStartupValidator validator,
    IOptions<OutboxRelayOptions> options,
    TimeProvider time,
    ILogger<OutboxRelayService> logger
) : BackgroundService
{
    private readonly CancellationTokenSource _inFlight = new();
    private readonly Lock _gate = new();
    private bool _isDisposed;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        validator.Validate();
        return options.Value.IsEnabled ? base.StartAsync(cancellationToken) : Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // The shutdown timeout (or an already cancelled token) also cancels the batch in flight.
        // Stopping is idempotent: again, concurrently or after Dispose (a test host stopped twice) it is a no-op.
        using var abandon = cancellationToken.Register(
            static state => ((OutboxRelayService)state!).AbandonInFlight(),
            this);
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
    }

    public override void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _inFlight.Dispose();
        }

        base.Dispose();
    }

    private void AbandonInFlight()
    {
        lock (_gate)
        {
            if (!_isDisposed)
            {
                _inFlight.Cancel();
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var inFlight = _inFlight.Token;
        while (!stoppingToken.IsCancellationRequested)
        {
            int relayed;
            try
            {
                relayed = await relay.RelayOnceAsync(inFlight).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (inFlight.IsCancellationRequested)
            {
                return;
            }
            // The loop must survive anything; RelayOnceAsync already isolates modules, this is the last guard.
#pragma warning disable CA1031
            catch (Exception exception)
#pragma warning restore CA1031
            {
                logger.RelayLoopFailed(exception);
                relayed = 0;
            }

            if (relayed > 0)
            {
                continue;
            }

            try
            {
                await signal.WaitAsync(options.Value.PollingInterval, time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
