using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.EntityFrameworkCore;

// Deleting old rows is safe on several instances at once, so it needs no lock and no job.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class ModuleTablesCleanup<TDbContext>(
    IServiceScopeFactory scopes,
    IEnumerable<ModuleTableCleanup<TDbContext>> tables,
    IOptions<ModuleTablesOptions> options,
    TimeProvider time,
    ILogger<ModuleTablesCleanup<TDbContext>> logger
) : BackgroundService
    where TDbContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CleanupInterval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                foreach (var table in tables)
                    await TryCleanAsync(table, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (stoppingToken.IsCancellationRequested
            && exception is OperationCanceledException or DbException)
        {
            // The host stops; SqlClient can answer a cancelled command with a SqlException.
        }
    }

    private async Task TryCleanAsync(ModuleTableCleanup<TDbContext> table, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
            await table.CleanAsync(db, options.Value, time.GetUtcNow(), ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The next run tries again; an escaping exception would stop the host.
        catch (Exception exception) when (!ct.IsCancellationRequested)
#pragma warning restore CA1031
        {
            CleanupFailed(logger, typeof(TDbContext).Name, exception);
        }
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Deleting old rows of the framework tables of {DbContext} failed; tried again later.")]
    private static partial void CleanupFailed(ILogger logger, string dbContext, Exception exception);
}

internal sealed record ModuleTableCleanup<TDbContext>(
    Func<TDbContext, ModuleTablesOptions, DateTimeOffset, CancellationToken, Task> CleanAsync)
    where TDbContext : DbContext;
