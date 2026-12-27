using Hangfire.Server;
using Hangfire.States;

namespace Moderato.Jobs.Hangfire;

internal static class HangfireJobParameters
{
    // Absent = 1.
    public const string AttemptName = "Moderato.Attempt";

    public const string DeduplicationKeyName = "Moderato.DeduplicationKey";

    public static int Attempt(PerformContext context) =>
        context.GetJobParameter<int?>(AttemptName, allowStale: true) ?? 1;

    public static int Attempt(ElectStateContext context) =>
        context.GetJobParameter<int?>(AttemptName, allowStale: true) ?? 1;
}
