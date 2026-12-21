using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>
/// Configures the job runtime of a host and its one adapter; see
/// <see cref="JobsServiceCollectionExtensions.AddModeratoJobs"/>.
/// </summary>
public sealed class ModeratoJobsBuilder
{
    private readonly List<Action<JsonSerializerOptions>> _json = [];

    internal ModeratoJobsBuilder(IServiceCollection services)
    {
        Services = services;
    }

    /// <summary>The host's services, for adapters.</summary>
    public IServiceCollection Services { get; }

    /// <summary>
    /// The retry policy of jobs registered without one; <see cref="JobRetryPolicy.Default"/> unless set.
    /// </summary>
    public JobRetryPolicy DefaultRetryPolicy
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = JobRetryPolicy.Default;

    /// <summary>
    /// The random numbers (0 inclusive to 1 exclusive) for retry jitter; <see cref="Random.Shared"/> unless set. Tests
    /// set a constant (0.5 = no jitter).
    /// </summary>
    [SuppressMessage(
        "Security",
        "CA5394:Do not use insecure randomness",
        Justification = "Retry jitter, not security.")]
    public Func<double> RandomSource
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = Random.Shared.NextDouble;

    internal string? AdapterName { get; private set; }

    internal IReadOnlyList<Action<JsonSerializerOptions>> JsonConfigurations => _json;

    /// <summary>
    /// Changes the JSON options of job arguments (web defaults; strongly typed values carry their own converter), e.g.
    /// to add a source-generated <c>JsonSerializerContext</c> as type info resolver.
    /// </summary>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The same builder, for chaining.</returns>
    public ModeratoJobsBuilder ConfigureJson(Action<JsonSerializerOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _json.Add(configure);
        return this;
    }

    /// <summary>
    /// For adapter packages (<c>UseInMemory</c>, <c>UseHangfire</c>): registers the adapter's <see cref="IJobBackend"/>
    /// and <see cref="IRecurringJobBackend"/>. One adapter per host.
    /// </summary>
    /// <param name="name">The adapter name, for error messages.</param>
    /// <param name="register">Registers the adapter's services.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">An adapter is already chosen.</exception>
    public ModeratoJobsBuilder UseAdapter(string name, Action<IServiceCollection> register)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(register);
        if (AdapterName is not null)
        {
            throw new InvalidOperationException(
                $"This host already uses job adapter '{AdapterName}'; one adapter per host, not also '{name}'.");
        }

        AdapterName = name;
        // shared with the runtime: never one of the adapter's own services
        Services.TryAddSingleton(TimeProvider.System);
        var before = Services.ToHashSet();
        register(Services);
        Services.AddSingleton(
            new JobsAdapterRegistration([.. Services.Where(descriptor => !before.Contains(descriptor))]));
        return this;
    }
}
