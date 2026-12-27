using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

namespace Moderato.Modules.AuthorizationServer;

// Every token is a row. Deleting is safe on several instances at once, so it needs no job module.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class TokenCleanup(
    IServiceScopeFactory scopes,
    SelfRegisteredClients clients,
    TimeProvider time,
    ILogger<TokenCleanup> logger
) : BackgroundService
{
    // A used refresh token is kept a while: using it again ends the connection (a stolen token).
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(14);

    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    // Two runs at once can be each other's deadlock.
    private readonly SemaphoreSlim _running = new(1, 1);

    public async Task RunAsync(CancellationToken ct)
    {
        await _running.WaitAsync(ct);
        try
        {
            await DeleteAsync(ct);
        }
        finally
        {
            _running.Release();
        }
    }

    public override void Dispose()
    {
        _running.Dispose();
        base.Dispose();
    }

    private async Task DeleteAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var threshold = time.GetUtcNow() - KeptFor;
        await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(threshold, ct);
        await scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>().PruneAsync(threshold, ct);
        await clients.RemoveUnusedAsync(ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await TryRunAsync(stoppingToken);
        }
        catch (Exception exception) when (stoppingToken.IsCancellationRequested
            && exception is OperationCanceledException or DbException)
        {
            // The host stops; SqlClient can answer a cancelled command with a SqlException.
        }
    }

    private async Task TryRunAsync(CancellationToken ct)
    {
        try
        {
            await RunAsync(ct);
        }
#pragma warning disable CA1031 // The next run tries again; an escaping exception would stop the host.
        catch (Exception exception) when (!ct.IsCancellationRequested)
#pragma warning restore CA1031
        {
            CleanupFailed(logger, exception);
        }
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Deleting ended tokens and unused clients failed; tried again later.")]
    private static partial void CleanupFailed(ILogger logger, Exception exception);
}
