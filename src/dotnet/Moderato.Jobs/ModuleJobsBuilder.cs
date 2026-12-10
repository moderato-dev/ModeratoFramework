using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>Registers the jobs and recurring jobs of one module, explicitly; see <see cref="JobsServiceCollectionExtensions.AddJobs"/>.</summary>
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

    /// <summary>Registers <typeparamref name="TJob"/> (scoped) as the one job for <typeparamref name="TArgs"/>.</summary>
    /// <typeparam name="TJob">The job.</typeparam>
    /// <typeparam name="TArgs">Its arguments; one job per arguments type in the whole host.</typeparam>
    /// <param name="name">
    /// <c>&lt;module&gt;.&lt;kebab-case-name&gt;</c> (<c>reservations.expire-hold</c>): stored with every pending job, so
    /// never rename a job while jobs can be pending.
    /// </param>
    /// <param name="retryPolicy">Overrides the host's default retry policy for this job.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The name is not valid or not in this module.</exception>
    /// <exception cref="InvalidOperationException">The name or the arguments type is already registered in this module.</exception>
    public ModuleJobsBuilder AddJob<TJob, TArgs>(string name, JobRetryPolicy? retryPolicy = null)
        where TJob : class, IJob<TArgs>
        where TArgs : notnull
    {
        JobNames.EnsureInModule(name, ModuleName, nameof(name));
        if (_jobs.Exists(j => j.Name == name))
        {
            throw new InvalidOperationException($"Job '{name}' is registered twice.");
        }

        if (_jobs.Exists(j => j.ArgsType == typeof(TArgs)))
        {
            throw new InvalidOperationException($"{typeof(TArgs).Name} already has a job; one arguments type has one job.");
        }

        _jobs.Add(new JobRegistration(ModuleName, name, typeof(TArgs), retryPolicy, static (serializer, json) =>
        {
            var args = serializer.Deserialize<TArgs>(json);
            return (scope, context, cancellationToken) => scope.GetRequiredService<TJob>().ExecuteAsync(args, context, cancellationToken);
        }));
        _services.Add(services => services.TryAddScoped<TJob>());
        return this;
    }

    /// <summary>
    /// Declares a recurring job, applied at host start through <see cref="IRecurringJobs"/>: added or updated; recurring jobs of
    /// this module that are no longer declared are removed. The job for <typeparamref name="TArgs"/> must be registered in
    /// this module.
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
    public ModuleJobsBuilder AddRecurring<TArgs>(string id, TArgs args, JobSchedule schedule, string ianaTimeZone, RecurringScope scope)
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
                $"Recurring job '{declaration.Id}': module '{ModuleName}' has no job for {declaration.ArgsType.Name}; register it with AddJob.");
        }

        return new ModuleJobs(ModuleName, [.. _jobs], [.. _recurring]);
    }

    internal void RegisterJobClasses(IServiceCollection services) => _services.ForEach(register => register(services));
}
