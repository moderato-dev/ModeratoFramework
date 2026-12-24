using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.Contract;

namespace Moderato.Jobs.Hangfire.Tests.Fixtures;

/// <summary>
/// The Hangfire adapter on SQL Server with a real Hangfire server (workers), driven on a virtual clock.
/// <para>
/// Hangfire decides "due" on its own clock (SQL Server's time), which cannot be faked. The adapter computes every time
/// it stores from the registered <see cref="TimeProvider"/>: here a <see cref="FakeTimeProvider"/> a year ahead of the
/// real clock, so Hangfire's own delayed-job scheduler never finds these jobs due. The host plays that scheduler on the
/// virtual clock instead (<see cref="EnqueueDueScheduledJobs"/>: exactly what Hangfire's <c>DelayedJobScheduler</c>
/// does, on another clock) and runs the adapter's recurring pass; workers run the jobs for real. Waiting = polling the
/// queue table until the jobs this call claimed have left it, never a fixed sleep. A call claims every job in the
/// queue, also one its own server already runs, except those an unfinished call claimed or another server runs.
/// Hangfire's own scheduler is proven separately on the system clock.
/// </para>
/// </summary>
public sealed class HangfireContractHost : IJobsContractHost
{
    public const string ConnectionStringName = "Jobs";

    /// <summary>A year ahead, at hh:mm:30 (the contract expects occurrences on whole minutes between steps).</summary>
    [SuppressMessage(
        "Moderato",
        "MOD0302",
        Justification = "Relative to SQL Server's real clock, which Hangfire uses and nothing can fake: a year ahead "
            + "keeps Hangfire's own scheduler away from these jobs.")]
    public static readonly DateTimeOffset Start =
        new(TimeProvider.System.GetUtcNow().UtcDateTime.Date.AddYears(1).AddHours(10).AddSeconds(30), TimeSpan.Zero);

    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(60);

    private readonly ServiceProvider _provider;
    private readonly FakeTimeProvider _time = new(Start);
    private readonly TimeProvider _clock;
    private readonly string _connectionString;
    private readonly OwnServers _ownServers = new();
    private readonly SemaphoreSlim _claiming = new(1, 1);
    private readonly ConcurrentDictionary<long, byte> _claimed = new();
    private IReadOnlyList<IHostedService> _hosted = [];

    private HangfireContractHost(
        string connectionString,
        Action<IServiceCollection> configureServices,
        Action<HangfireJobsOptions>? options,
        TimeProvider? clock)
    {
        _connectionString = connectionString;
        _clock = clock ?? _time;
        var services = new ServiceCollection();
        services.AddSingleton(_clock);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { [$"ConnectionStrings:{ConnectionStringName}"] = connectionString })
            .Build());
        configureServices(services);
        services.AddModeratoJobs(jobs => jobs.UseHangfire(ConnectionStringName, o =>
        {
            o.WorkerCount = 4;

            // The adapter's recurring poller ticks on the virtual clock; the host triggers occurrences itself.
            o.SchedulePollingInterval = TimeSpan.FromDays(1);
            options?.Invoke(o);
        }));
        _provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        ((JobFilterProviderCollection)Storage.Filters).OfType<JobFilterCollection>().Single().Add(_ownServers);
    }

    public IServiceProvider Services => _provider;

    public DateTimeOffset Now => _clock.GetUtcNow();

    /// <summary>The virtual clock (unless the host runs on another clock).</summary>
    public FakeTimeProvider Time => _time;

    internal HangfireJobsStorage Storage => _provider.GetRequiredService<HangfireJobsStorage>();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Empties the database (schema kept), builds the host and starts its hosted services.</summary>
    public static async Task<HangfireContractHost> StartAsync(
        HangfireDatabase database,
        Action<IServiceCollection> configureServices,
        Action<HangfireJobsOptions>? options = null)
    {
        await database.ResetAsync();
        return await StartAsync(database.ConnectionString, configureServices, options);
    }

    /// <summary>
    /// Builds a host on a database as it is (another server sharing the storage, a restart) and starts it.
    /// </summary>
    public static async Task<HangfireContractHost> StartAsync(
        string connectionString,
        Action<IServiceCollection> configureServices,
        Action<HangfireJobsOptions>? options = null,
        TimeProvider? clock = null)
    {
        var host = new HangfireContractHost(connectionString, configureServices, options, clock);
        await host.StartHostedServicesAsync();
        return host;
    }

    public async Task RunDueJobsAsync()
    {
        IReadOnlySet<long> claimed;
        do
        {
            claimed = await ClaimDueJobsAsync();
            try
            {
                await WaitUntilLeftQueueAsync(claimed);
            }
            finally
            {
                foreach (var jobId in claimed)
                {
                    _claimed.TryRemove(jobId, out _);
                }
            }
        }
        while (claimed.Count > 0 || (await NextDueAtAsync() is { } due && due <= Now));
    }

    public async Task AdvanceAsync(TimeSpan duration)
    {
        var target = Now + duration;
        await RunDueJobsAsync();
        while (await NextDueAtAsync() is { } due && due <= target)
        {
            MoveClockTo(due);
            await RunDueJobsAsync();
        }

        MoveClockTo(target);
        await RunDueJobsAsync();
    }

    /// <summary>Stops the hosted services (the Hangfire server too), lets the time pass, starts them again.</summary>
    public async Task SimulateDowntimeAsync(TimeSpan duration)
    {
        await StopHostedServicesAsync();
        _time.Advance(duration);
        await StartHostedServicesAsync();
    }

    public Task<bool> IsDeadAsync(string jobId)
    {
        using var connection = Storage.Storage.GetConnection();
        return Task.FromResult(connection.GetStateData(jobId)?.Name == FailedState.StateName);
    }

    public async Task StopHostedServicesAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        foreach (var service in _hosted.Reverse())
        {
            await service.StopAsync(timeout.Token);
        }
    }

    public async Task StartHostedServicesAsync()
    {
        _hosted = [.. _provider.GetServices<IHostedService>()];
        foreach (var service in _hosted)
        {
            await service.StartAsync(Cancel);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopHostedServicesAsync();
        await _provider.DisposeAsync();
        _claiming.Dispose();
    }

    /// <summary>
    /// One call at a time, so a job a worker starts at once is claimed before a later call looks at the queue.
    /// </summary>
    private async Task<IReadOnlySet<long>> ClaimDueJobsAsync()
    {
        await _claiming.WaitAsync(Cancel);
        try
        {
            EnqueueDueScheduledJobs();
            await _provider.GetRequiredService<HangfireRecurringScheduler>().TriggerDueAsync(Cancel);
            var jobIds = await QueuedJobIdsAsync();
            jobIds.RemoveWhere(jobId => _claimed.ContainsKey(jobId) || RunsOnAnotherServer(jobId));
            foreach (var jobId in jobIds)
            {
                _claimed.TryAdd(jobId, 0);
            }

            return jobIds;
        }
        finally
        {
            _claiming.Release();
        }
    }

    private bool RunsOnAnotherServer(long jobId)
    {
        using var connection = Storage.Storage.GetConnection();
        var state = connection.GetStateData(jobId.ToString(CultureInfo.InvariantCulture));
        return state?.Name == ProcessingState.StateName && !_ownServers.Contains(state.Data["ServerId"]);
    }

    /// <summary>
    /// What Hangfire's <c>DelayedJobScheduler</c> does, on the virtual clock: due scheduled jobs go to their queue.
    /// </summary>
    private void EnqueueDueScheduledJobs()
    {
        using var connection = (JobStorageConnection)Storage.Storage.GetConnection();
        foreach (var entry in connection.GetFirstByLowestScoreFromSet(
            "schedule",
            0,
            JobHelper.ToTimestamp(Now.UtcDateTime),
            1000))
        {
            var colon = entry.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
            {
                _ = Storage.StateChanger.ChangeState(
                    new StateChangeContext(
                        Storage.Storage,
                        connection,
                        entry,
                        new EnqueuedState(),
                        ScheduledState.StateName));
                continue;
            }

            using var transaction = connection.CreateWriteTransaction();
            transaction.RemoveFromSet("schedule", entry);
            transaction.AddToQueue(entry[..colon], entry[(colon + 1)..]);
            transaction.Commit();
        }
    }

    private void MoveClockTo(DateTimeOffset target)
    {
        var step = target - Now;
        if (step > TimeSpan.Zero)
        {
            _time.Advance(step);
        }
    }

    private async Task WaitUntilLeftQueueAsync(IReadOnlySet<long> claimed)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var queued = await QueuedJobIdsAsync();
            if (!queued.Overlaps(claimed))
            {
                return;
            }

            if (waited.Elapsed > DrainTimeout)
            {
                throw new TimeoutException(
                    $"Jobs {string.Join(", ", queued.Intersect(claimed))} still queued or running after "
                    + $"{DrainTimeout}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), Cancel);
        }
    }

    private async Task<DateTimeOffset?> NextDueAtAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new SqlCommand(
            "SELECT MIN(Score) FROM [hangfire].[Set] WHERE [Key] IN ('schedule', "
            + $"'{HangfireStorageKeys.RecurringSet}')",
            connection);
        return await command.ExecuteScalarAsync(Cancel) is double score
            ? DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(score * 1000))
            : null;
    }

    private async Task<HashSet<long>> QueuedJobIdsAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new SqlCommand("SELECT JobId FROM [hangfire].[JobQueue]", connection);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var ids = new HashSet<long>();
        while (await reader.ReadAsync(Cancel))
        {
            ids.Add(reader.GetInt64(0));
        }

        return ids;
    }
}
