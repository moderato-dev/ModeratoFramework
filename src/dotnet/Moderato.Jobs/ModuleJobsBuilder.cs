using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>
/// Registers the jobs and recurring jobs of one module, explicitly; see
/// <see cref="JobsServiceCollectionExtensions.AddJobs"/>.
/// </summary>
public sealed class ModuleJobsBuilder
{
    private readonly List<JobRegistration> _jobs = [];
    private readonly List<RecurringDeclaration> _recurring = [];
    private readonly List<Action<IServiceCollection>> _services = [];

    internal ModuleJobsBuilder(string moduleName)
    {
        ModuleName = moduleName;
    }

    /// <summary>The module name: the prefix of every job name and recurring job ID.</summary>
    public string ModuleName { get; }

    /// <summary>
    /// Registers <typeparamref name="TJob"/> (scoped) under its name (<see cref="IJob.Name"/>) as the one job for its
    /// arguments type (the <c>TArgs</c> of its <see cref="IJob{TArgs}"/>).
    /// </summary>
    /// <typeparam name="TJob">The job; one job per arguments type in the whole host.</typeparam>
    /// <param name="retryPolicy">Overrides the host's default retry policy for this job.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The name is not <c>&lt;module&gt;.&lt;kebab-case-name&gt;</c> of this
    /// module.</exception>
    /// <exception cref="InvalidOperationException">The name or the arguments type is already registered in this
    /// module.</exception>
    public ModuleJobsBuilder AddJob<TJob>(JobRetryPolicy? retryPolicy = null)
        where TJob : class, IJob
    {
        var name = TJob.Name;
        JobNames.EnsureInModule(name, ModuleName, $"{typeof(TJob).Name}.Name");
        var registrar = new Registrar<TJob>(this, name, retryPolicy);
        TJob.Accept<TJob>(registrar);
        if (!registrar.HasVisited)
        {
            throw new InvalidOperationException(
                $"{typeof(TJob).Name} handed no arguments type to the registration: implement IJob<TArgs> instead of "
                + "IJob.Accept.");
        }

        return this;
    }

    /// <summary>
    /// Declares a recurring job, applied at host start through <see cref="IRecurringJobs"/>: added or updated;
    /// recurring jobs of this module that are no longer declared are removed. The job for <typeparamref name="TArgs"/>
    /// must be registered in this module.
    /// </summary>
    /// <typeparam name="TArgs">The arguments type.</typeparam>
    /// <param name="id">The recurring job ID: <c>&lt;module&gt;.&lt;kebab-case-name&gt;</c>.</param>
    /// <param name="args">The arguments of every occurrence.</param>
    /// <param name="schedule">When it runs.</param>
    /// <param name="ianaTimeZone">The IANA time zone of the schedule (<c>Europe/Brussels</c>, <c>Etc/UTC</c>).</param>
    /// <param name="scope">Host or per tenant.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentException">Invalid ID, default schedule or unknown/non-IANA time zone.</exception>
    /// <exception cref="InvalidOperationException">The ID is declared twice.</exception>
    public ModuleJobsBuilder AddRecurring<TArgs>(
        string id,
        TArgs args,
        JobSchedule schedule,
        string ianaTimeZone,
        RecurringScope scope)
        where TArgs : notnull
    {
        JobNames.EnsureInModule(id, ModuleName, nameof(id));
        ArgumentNullException.ThrowIfNull(args);
        if (schedule == default)
        {
            throw new ArgumentException("Use JobSchedule.Cron or JobSchedule.Every.", nameof(schedule));
        }

        JobTimeZones.Find(ianaTimeZone, nameof(ianaTimeZone));
        if (!Enum.IsDefined(scope))
        {
            throw new ArgumentOutOfRangeException(nameof(scope), scope, "Host or PerTenant.");
        }

        if (_recurring.Exists(r => r.Id == id))
        {
            throw new InvalidOperationException($"Recurring job '{id}' is declared twice.");
        }

        _recurring.Add(new RecurringDeclaration(id, typeof(TArgs), scope, (recurring, cancellationToken) =>
            recurring.AddOrUpdateAsync(id, args, schedule, ianaTimeZone, scope, cancellationToken)));
        return this;
    }

    internal ModuleJobs Build()
    {
        foreach (var declaration in _recurring.Where(r => !_jobs.Exists(j => j.ArgsType == r.ArgsType)))
        {
            throw new InvalidOperationException(
                $"Recurring job '{declaration.Id}': module '{ModuleName}' has no job for {declaration.ArgsType.Name}; "
                + "register it with AddJob.");
        }

        return new ModuleJobs(ModuleName, [.. _jobs], [.. _recurring]);
    }

    internal void RegisterJobClasses(IServiceCollection services) => _services.ForEach(register => register(services));

    private void Add<TJob, TArgs>(string name, JobRetryPolicy? retryPolicy)
        where TJob : class, IJob
        where TArgs : notnull
    {
        if (!typeof(IJob<TArgs>).IsAssignableFrom(typeof(TJob)))
        {
            throw new InvalidOperationException($"{typeof(TJob).Name} does not implement IJob<{typeof(TArgs).Name}>.");
        }

        if (_jobs.Exists(j => j.Name == name))
        {
            throw new InvalidOperationException($"Job '{name}' is registered twice.");
        }

        if (_jobs.Exists(j => j.ArgsType == typeof(TArgs)))
        {
            throw new InvalidOperationException(
                $"{typeof(TArgs).Name} already has a job; one arguments type has one job.");
        }

        _jobs.Add(new JobRegistration(ModuleName, name, typeof(TArgs), retryPolicy, static (serializer, json) =>
        {
            var args = serializer.Deserialize<TArgs>(json);
            return (scope, context, cancellationToken) => ((IJob<TArgs>)scope.GetRequiredService<TJob>()).ExecuteAsync(
                args,
                context,
                cancellationToken);
        }));
        _services.Add(services => services.TryAddScoped<TJob>());
    }

    /// <summary>
    /// Receives the job's arguments type from <see cref="IJob.Accept{TSelf}"/>: typed closures, no reflection. Accepts
    /// exactly one visit with exactly <typeparamref name="TExpected"/>: a hand-written <c>Accept</c> could hand over
    /// another job or none.
    /// </summary>
    private sealed class Registrar<TExpected>(
        ModuleJobsBuilder builder,
        string name,
        JobRetryPolicy? retryPolicy
    ) : IJobTypeVisitor
        where TExpected : class, IJob
    {
        public bool HasVisited { get; private set; }

        public void Visit<TJob, TArgs>()
            where TJob : class, IJob
            where TArgs : notnull
        {
            if (typeof(TJob) != typeof(TExpected))
            {
                throw new InvalidOperationException(
                    $"{typeof(TExpected).Name} handed {typeof(TJob).Name} to the registration: a job registers only "
                    + "itself; implement IJob<TArgs> instead of IJob.Accept.");
            }

            if (HasVisited)
            {
                throw new InvalidOperationException(
                    $"{typeof(TExpected).Name} handed itself to the registration more than once: one job has one "
                    + "arguments type.");
            }

            HasVisited = true;
            builder.Add<TJob, TArgs>(name, retryPolicy);
        }
    }
}
