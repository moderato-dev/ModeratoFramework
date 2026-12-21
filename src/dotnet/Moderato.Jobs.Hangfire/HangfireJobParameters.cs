using Hangfire.Server;
using Hangfire.States;

namespace Moderato.Jobs.Hangfire;

/// <summary>The Hangfire job parameters the adapter keeps next to a background job.</summary>
internal static class HangfireJobParameters
{
    /// <summary>The number of the next (or running) attempt; absent = 1.</summary>
    public const string AttemptName = "Moderato.Attempt";

    /// <summary>The deduplication key the job was stored with, if any.</summary>
    public const string DeduplicationKeyName = "Moderato.DeduplicationKey";

    public static int Attempt(PerformContext context) =>
        context.GetJobParameter<int?>(AttemptName, allowStale: true) ?? 1;

    public static int Attempt(ElectStateContext context) =>
        context.GetJobParameter<int?>(AttemptName, allowStale: true) ?? 1;
}
