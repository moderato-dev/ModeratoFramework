using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs.Contract;

/// <summary>
/// Base of the job adapter contract tests: shared source, linked into each adapter's test project
/// (<c>&lt;Compile Include="../Shared/JobsContract/**/*.cs" LinkBase="Contract" /&gt;</c>; the project needs
/// <c>&lt;Using Include="Xunit" /&gt;</c> and references Moderato.Jobs, Moderato.MultiTenancy and Moderato.Auditing).
/// An adapter derives one sealed class per contract and implements <see cref="StartHostAsync"/>.
/// </summary>
public abstract class JobsContract : IAsyncDisposable
{
    /// <summary>The module of the contract jobs.</summary>
    public const string Module = "contract";

    /// <summary>Retries of the contract jobs: 3 attempts, 5 s then 10 s, no jitter.</summary>
    public static readonly JobRetryPolicy RetryPolicy = new()
    {
        MaxAttempts = 3,
        InitialDelay = TimeSpan.FromSeconds(5),
        BackoffFactor = 2,
        Jitter = 0
    };

    private IJobsContractHost? _host;

    protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    protected IJobsContractHost Host => _host ?? throw new InvalidOperationException("Call StartAsync first.");

    protected ContractProbe Probe => Host.Services.GetRequiredService<ContractProbe>();

    protected ContractTenants Tenants => Host.Services.GetRequiredService<ContractTenants>();

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Builds and starts a host: <paramref name="configureServices"/>, then the adapter (<c>AddModeratoJobs(j =>
    /// j.UseX())</c>) and its time source, then the hosted services are started.
    /// </summary>
    /// <param name="configureServices">The contract's services: jobs, tenants, context.</param>
    /// <returns>The started host.</returns>
    protected abstract Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices);

    protected async Task StartAsync(Action<ModuleJobsBuilder>? recurring = null) =>
        _host = await StartHostAsync(services =>
        {
            services.AddLogging();
            services.AddSingleton<ContractProbe>();
            services.AddSingleton<ContractTenants>();
            services.AddSingleton<ITenantCatalog>(provider => provider.GetRequiredService<ContractTenants>());
            services.AddModeratoMultiTenancy();
            services.AddModeratoAuditing();
            services.AddJobs(Module, jobs =>
            {
                jobs.AddJob<ProbeJob>(RetryPolicy)
                    .AddJob<HostTickJob>(RetryPolicy)
                    .AddJob<TenantTickJob>(RetryPolicy);
                recurring?.Invoke(jobs);
            });
        });

    /// <summary>Schedules from a new scope; optionally of a tenant and a user.</summary>
    protected async Task<T> FromScopeAsync<T>(
        Func<IJobScheduler, Task<T>> schedule,
        string? tenant = null,
        string? user = null)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        if (tenant is not null)
        {
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        }

        if (user is not null)
        {
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(user);
        }

        return await schedule(scope.ServiceProvider.GetRequiredService<IJobScheduler>());
    }

    protected Task<string> EnqueueAsync(
        string key,
        JobOptions? options = null,
        string? tenant = null,
        string? user = null) =>
        FromScopeAsync(
            scheduler => scheduler.EnqueueAsync(new ProbeArgs(key), options ?? JobOptions.Default, Cancel),
            tenant,
            user);

    protected Task<string> ScheduleAsync(string key, DateTimeOffset runAt, JobOptions? options = null) =>
        FromScopeAsync(
            scheduler => scheduler.ScheduleAsync(new ProbeArgs(key), runAt, options ?? JobOptions.Default, Cancel));

    /// <summary>Makes every run of the probe job with <paramref name="key"/> fail.</summary>
    protected void Failing(string key, Exception? exception = null) =>
        Probe.Script = (run, _) => run.Key == key
            ? throw exception ?? new InvalidOperationException("Scripted failure.")
            : Task.CompletedTask;

    /// <summary>
    /// The job for <paramref name="key"/> returns <c>JobOutcome.From(new ContractOrderGoneError(key))</c>: rejected,
    /// dead at once.
    /// </summary>
    protected void Rejecting(string key) =>
        Probe.Outcome = run => run.Key == key ? JobOutcome.From(new ContractOrderGoneError(key)) : JobOutcome.Succeeded;

    protected static CultureInfo Culture(string name) => CultureInfo.GetCultureInfo(name);
}
