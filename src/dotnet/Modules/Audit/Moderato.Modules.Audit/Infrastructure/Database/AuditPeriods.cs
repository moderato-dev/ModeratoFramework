using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moderato.Modules.Audit.Infrastructure.Database;

// Safe on several instances at once (the procedure takes a lock), so it needs no job module.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed partial class AuditPeriods(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<AuditPeriods> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    public async Task AddAsync(CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var db = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
            await db.Database.ExecuteSqlAsync($"EXEC [audit].[AddAuditPeriods]", cancellationToken)
                .ConfigureAwait(false);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                await TryAddAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (stoppingToken.IsCancellationRequested
            && exception is OperationCanceledException or DbException)
        {
            // The host stops; SqlClient can answer a cancelled command with a SqlException.
        }
    }

    private async Task TryAddAsync(CancellationToken cancellationToken)
    {
        try
        {
            await AddAsync(cancellationToken).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The next run tries again; an escaping exception would stop the host.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            LogAddFailed(logger, exception);
        }
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "The next audit periods could not be made; tried again later. Records are still stored.")]
    private static partial void LogAddFailed(ILogger logger, Exception exception);
}
