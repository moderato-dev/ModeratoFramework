using Hangfire;
using Hangfire.Common;
using Hangfire.SqlServer;
using Hangfire.States;
using Microsoft.Data.SqlClient;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// The Hangfire objects of one host, created explicitly instead of through Hangfire's static configuration
/// (<c>JobStorage.Current</c>, <c>GlobalJobFilters</c>): the SQL Server storage in its own schema and the adapter's filters
/// (outcome, deduplication, statistics). Hangfire's global <c>AutomaticRetry</c> and <c>CaptureCulture</c> filters are not
/// among them: the runtime owns retries and the context carries the culture.
/// </summary>
internal sealed class HangfireJobsStorage
{
    public HangfireJobsStorage(string connectionString, HangfireJobsOptions options, TimeProvider time)
    {
        ConnectionString = connectionString;
        SchemaName = options.SchemaName;
        Queue = options.Queue;
        Storage = new SqlServerStorage(() => new SqlConnection(connectionString), new SqlServerStorageOptions
        {
            SchemaName = options.SchemaName,
            QueuePollInterval = options.QueuePollInterval,

            // No I/O when the storage is created: the schema is installed or checked by HangfireSchemaInitializer at start,
            // which requires the latest schema version; these are the values Hangfire would detect for it.
            PrepareSchemaIfNecessary = false,
            TryAutoDetectSchemaDependentOptions = false,
            UseRecommendedIsolationLevel = true,
            UseIgnoreDupKeyOption = true,
            DisableGlobalLocks = true,
            DeleteExpiredBatchSize = 10_000,
        });

        var filters = new JobFilterCollection();
        filters.Add(new StatisticsHistoryAttribute());
        filters.Add(new OutcomeStateFilter(time));
        filters.Add(new DeduplicationStateFilter());
        Filters = new JobFilterProviderCollection(filters, new JobFilterAttributeFilterProvider());
        Client = new BackgroundJobClient(Storage, Filters);
        StateChanger = new BackgroundJobStateChanger(Filters);
    }

    public string ConnectionString { get; }

    public string SchemaName { get; }

    public string Queue { get; }

    public JobStorage Storage { get; }

    public IJobFilterProvider Filters { get; }

    public BackgroundJobClient Client { get; }

    public IBackgroundJobStateChanger StateChanger { get; }
}
