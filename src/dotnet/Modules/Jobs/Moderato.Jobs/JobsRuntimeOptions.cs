using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

internal sealed record JobsRuntimeOptions(
    string AdapterName,
    JobRetryPolicy DefaultRetryPolicy,
    Func<double> RandomSource);
