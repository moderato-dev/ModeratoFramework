using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

internal delegate Task<JobOutcome> JobInvocation(
    IServiceProvider scope,
    JobContext context,
    CancellationToken cancellationToken);

internal sealed record JobRegistration(
    string ModuleName,
    string Name,
    Type ArgsType,
    JobRetryPolicy? RetryPolicy,
    Func<JobSerializer, string, JobInvocation> Prepare
);
