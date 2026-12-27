using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Modules.Identity.Infrastructure.Database;

namespace Moderato.Modules.Identity.Infrastructure;

// Deleting is safe on several instances at once, so it needs no job module.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed partial class SignInHistoryCleanup(
    IServiceScopeFactory scopes,
    IOptions<IdentityModuleOptions> options,
    TimeProvider time,
    ILogger<SignInHistoryCleanup> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    // An open session stays longer than the history may: only its device and address go.
    public async Task RunAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        var now = time.GetUtcNow();
        var threshold = now - options.Value.SignInHistoryKeptFor;
        var old = db.UserSessions.IgnoreQueryFilters().Where(row => row.SignedInAt < threshold);
        await old.Where(row => row.EndedAt != null || row.ExpiresAt < now).ExecuteDeleteAsync(ct);
        await old.Where(row => row.UserAgent != null || row.IpAddress != null).ExecuteUpdateAsync(
            row => row.SetProperty(r => r.UserAgent, (string?)null).SetProperty(r => r.IpAddress, (string?)null),
            ct);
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
        Message = "Deleting old sign-ins failed; tried again later.")]
    private static partial void CleanupFailed(ILogger logger, Exception exception);
}
