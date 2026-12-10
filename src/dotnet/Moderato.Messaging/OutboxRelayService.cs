using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging;

/// <summary>
/// Runs <see cref="OutboxRelay"/> in the background: a pass right after a nudge or the polling interval, again at once while
/// passes find messages. Validates the topology on start. On stop, the batch in flight finishes (until the host's shutdown
/// timeout cancels it); unsent leases simply expire.
/// </summary>
internal sealed class OutboxRelayService(
    OutboxRelay relay,
    OutboxSignal signal,
    MessagingStartupValidator validator,
    IOptions<OutboxRelayOptions> options,
    TimeProvider time,
    ILogger<OutboxRelayService> logger) : BackgroundService
{
    private readonly CancellationTokenSource _inFlight = new();

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        validator.Validate();
        return options.Value.IsEnabled ? base.StartAsync(cancellationToken) : Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // The shutdown timeout (or an already cancelled token) also cancels the batch in flight.
        using var abandon = cancellationToken.Register(_inFlight.Cancel);
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _inFlight.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            int relayed;
            try
            {
                relayed = await relay.RelayOnceAsync(_inFlight.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_inFlight.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The loop must survive anything; RelayOnceAsync already isolates modules, this is the last guard.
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
