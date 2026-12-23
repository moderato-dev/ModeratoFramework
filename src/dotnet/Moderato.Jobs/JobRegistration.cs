using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>Runs a job whose arguments are already read, in the given scope.</summary>
internal delegate Task<JobOutcome> JobInvocation(
    IServiceProvider scope,
    JobContext context,
    CancellationToken cancellationToken);

/// <summary>
/// One registered job. <see cref="Prepare"/> is a typed closure created by <c>AddJob&lt;TJob&gt;</c>: reads the
/// arguments and resolves the job without reflection.
/// </summary>
internal sealed record JobRegistration(
    string ModuleName,
    string Name,
    Type ArgsType,
    JobRetryPolicy? RetryPolicy,
    Func<JobSerializer, string, JobInvocation> Prepare
);
