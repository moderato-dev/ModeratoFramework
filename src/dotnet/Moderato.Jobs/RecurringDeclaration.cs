using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

internal sealed record RecurringDeclaration(
    string Id,
    Type ArgsType,
    RecurringScope Scope,
    Func<IRecurringJobs, CancellationToken, Task> ApplyAsync
);
