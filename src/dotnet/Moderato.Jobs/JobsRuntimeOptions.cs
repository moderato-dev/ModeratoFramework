using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>What <see cref="ModeratoJobsBuilder"/> configured; a singleton instance.</summary>
internal sealed record JobsRuntimeOptions(
    string AdapterName,
    JobRetryPolicy DefaultRetryPolicy,
    Func<double> RandomSource);
