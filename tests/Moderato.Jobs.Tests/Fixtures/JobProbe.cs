using System.Diagnostics;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Tests.Fixtures;

/// <summary>What the test jobs saw, and what they do when they run (succeed by default).</summary>
public sealed class JobProbe
{
    private readonly List<JobRun> _runs = [];

    public IReadOnlyList<JobRun> Runs
    {
        get
        {
            lock (_runs)
            {
                return [.. _runs];
            }
        }
    }

    public Func<JobContext, CancellationToken, Task> Script { get; set; } = (_, _) => Task.CompletedTask;

    public Task RunAsync(object args, JobContext context, IServiceProvider scope, CancellationToken cancellationToken)
    {
        lock (_runs)
        {
            _runs.Add(new JobRun(args, context, scope, Activity.Current));
        }

        return Script(context, cancellationToken);
    }
}

public sealed record JobRun(object Args, JobContext Context, IServiceProvider Scope, Activity? Activity);
