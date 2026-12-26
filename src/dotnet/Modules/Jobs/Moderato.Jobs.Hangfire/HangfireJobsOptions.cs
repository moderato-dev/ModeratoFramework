using System.Buffers;

namespace Moderato.Jobs.Hangfire;

/// <summary>Options of the Hangfire job adapter (<see cref="HangfireJobsBuilderExtensions.UseHangfire"/>).</summary>
public sealed class HangfireJobsOptions
{
    private static readonly SearchValues<char> QueueCharacters = SearchValues.Create(
        "abcdefghijklmnopqrstuvwxyz0123456789_-");

    /// <summary>
    /// The SQL Server schema of Hangfire's tables; its own, never a module's. Default <c>hangfire</c>.
    /// </summary>
    public string SchemaName
    {
        get;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value;
        }
    } = "hangfire";

    /// <summary>
    /// Whether the host installs or upgrades Hangfire's schema at start (needs DDL rights). Off by default: the deploy
    /// pipeline installs it with <see cref="HangfireJobsSchema.InstallAsync"/> and the host only checks the version. On
    /// for local runs.
    /// </summary>
    public bool IsSchemaInstalledAtStart { get; set; }

    /// <summary>
    /// The Hangfire queue this host puts its jobs in: lowercase letters, digits, <c>_</c> and <c>-</c>. Default
    /// <c>default</c>.
    /// </summary>
    public string Queue
    {
        get;
        set => field = ValidQueue(value);
    } = "default";

    /// <summary>The queues the host's server takes jobs from; default only <see cref="Queue"/>.</summary>
    public IReadOnlyList<string> ServerQueues
    {
        get => field ?? [Queue];
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value.Count == 0
                ? throw new ArgumentException("At least one queue.", nameof(value))
                : [.. value.Select(ValidQueue)];
        }
    }

    /// <summary>
    /// Whether the host runs a Hangfire server (workers and the recurring scheduler). Off: the host only stores jobs.
    /// </summary>
    public bool IsServerEnabled { get; set; } = true;

    /// <summary>
    /// The number of workers; <see langword="null"/> = Hangfire's default (5 per processor, at most 20).
    /// </summary>
    public int? WorkerCount
    {
        get;
        set =>
            field = value is < 1
                ? throw new ArgumentOutOfRangeException(nameof(value), value, "At least one worker.")
                : value;
    }

    /// <summary>
    /// How often scheduled jobs (Hangfire) and recurring occurrences (this adapter) are checked. Default 15 s; more
    /// than zero.
    /// </summary>
    public TimeSpan SchedulePollingInterval
    {
        get;
        set =>
            field = value > TimeSpan.Zero
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "More than zero.");
    } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How often an idle worker polls the SQL Server queue; zero (default) = Hangfire's sub-second polling.
    /// </summary>
    public TimeSpan QueuePollInterval
    {
        get;
        set =>
            field = value >= TimeSpan.Zero
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "Not negative.");
    } = TimeSpan.Zero;

    /// <summary>
    /// How long running attempts may go on after the host starts stopping, before their cancellation token is cancelled
    /// (then interrupted: they run again, same attempt, after restart). Default zero: at once. Keep it below the host's
    /// shutdown timeout.
    /// </summary>
    public TimeSpan StopTimeout
    {
        get;
        set =>
            field = value >= TimeSpan.Zero
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "Not negative.");
    } = TimeSpan.Zero;

    private static string ValidQueue(string queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        return queue.Length > 0 && !queue.AsSpan().ContainsAnyExcept(QueueCharacters)
            ? queue
            : throw new ArgumentException(
                $"'{queue}' is not a Hangfire queue name: lowercase letters, digits, '_' and '-' only.",
                nameof(queue));
    }
}
