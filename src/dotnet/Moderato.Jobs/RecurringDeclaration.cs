using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>One <c>AddRecurring</c>; <see cref="ApplyAsync"/> is a typed closure over the arguments.</summary>
internal sealed record RecurringDeclaration(
    string Id,
    Type ArgsType,
    RecurringScope Scope,
    Func<IRecurringJobs, CancellationToken, Task> ApplyAsync
);
