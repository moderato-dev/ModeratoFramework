using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Jobs.Contract;

public sealed record ProbeArgs(string Key);

public sealed record HostTickArgs;

public sealed record TenantTickArgs;

/// <summary>The thing a contract job works on is gone: rejected, dead at once.</summary>
public sealed record ContractOrderGoneError(string Key) : NotFoundError("contract.order-gone");

/// <summary>Records what a contract job saw, then runs <see cref="ContractProbe.Script"/>.</summary>
public sealed class ProbeJob(
    ContractProbe probe,
    IServiceProvider scope
) : IJob<ProbeArgs>
{
    public static string Name => "contract.probe";

    public async Task<JobOutcome> ExecuteAsync(ProbeArgs args, JobContext context, CancellationToken cancellationToken)
    {
        var run = probe.Record(args.Key, context, scope);
        probe.AddEffect(args.Key);
        await probe.Script(run, cancellationToken);
        return probe.Outcome(run);
    }
}

public sealed class HostTickJob(
    ContractProbe probe,
    IServiceProvider scope
) : IJob<HostTickArgs>
{
    public static string Name => "contract.host-tick";

    public async Task<JobOutcome> ExecuteAsync(
        HostTickArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        var run = probe.Record(key: null, context, scope);
        await probe.Script(run, cancellationToken);
        return probe.Outcome(run);
    }
}

public sealed class TenantTickJob(
    ContractProbe probe,
    IServiceProvider scope
) : IJob<TenantTickArgs>
{
    public static string Name => "contract.tenant-tick";

    public async Task<JobOutcome> ExecuteAsync(
        TenantTickArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        var run = probe.Record(key: null, context, scope);
        await probe.Script(run, cancellationToken);
        return probe.Outcome(run);
    }
}

/// <summary>
/// What the contract jobs saw, the idempotent effects they had, and what they do (succeed unless scripted).
/// </summary>
public sealed class ContractProbe
{
    private readonly List<ContractRun> _runs = [];
    private readonly HashSet<string> _effects = new(StringComparer.Ordinal);

    public Func<ContractRun, CancellationToken, Task> Script { get; set; } = (_, _) => Task.CompletedTask;

    /// <summary>What a run returns after <see cref="Script"/> (an exception there wins).</summary>
    public Func<ContractRun, JobOutcome> Outcome { get; set; } = _ => JobOutcome.Succeeded;

    public IReadOnlyList<ContractRun> Runs
    {
        get
        {
            lock (_runs)
            {
                return [.. _runs];
            }
        }
    }

    public IReadOnlyCollection<string> Effects
    {
        get
        {
            lock (_effects)
            {
                return [.. _effects];
            }
        }
    }

    public IReadOnlyList<ContractRun> RunsOf(string jobName) => [.. Runs.Where(r => r.Context.Name == jobName)];

    public ContractRun Record(string? key, JobContext context, IServiceProvider scope)
    {
        var audit = scope.GetRequiredService<IAuditContext>().Current;
        var user = scope.GetRequiredService<ICurrentUser>();
        var run = new ContractRun(
            key,
            context,
            scope,
            scope.GetRequiredService<ITenantContext>().TenantId,
            user.UserId,
            user.SystemActor,
            user.TriggeredByUserId,
            CultureInfo.CurrentCulture.Name,
            CultureInfo.CurrentUICulture.Name,
            audit?.Key,
            audit?.ParentId,
            Activity.Current?.TraceId);
        lock (_runs)
        {
            _runs.Add(run);
        }

        return run;
    }

    public void AddEffect(string key)
    {
        lock (_effects)
        {
            _effects.Add(key);
        }
    }
}

public sealed record ContractRun(
    string? Key,
    JobContext Context,
    IServiceProvider Scope,
    TenantId? TenantId,
    string? UserId,
    string? SystemActor,
    string? TriggeredByUserId,
    string Culture,
    string UICulture,
    string? AuditKey,
    AuditScopeId? AuditParentId,
    ActivityTraceId? TraceId
);

/// <summary>A tenant catalog the tests change while the host runs.</summary>
public sealed class ContractTenants : ITenantCatalog
{
    private readonly Collection<TenantInfo> _tenants = [
        new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme"),
        new(TenantId.Parse(TestTenants.Globex, null), TenantSlug.From("globex"), "Globex")
    ];

    public void Add(string tenantId)
    {
        lock (_tenants)
        {
            _tenants.Add(new TenantInfo(TenantId.Parse(tenantId, null), TenantSlug.From("added"), "Added"));
        }
    }

    public void SetStatus(string tenantId, TenantStatus status)
    {
        lock (_tenants)
        {
            var index = _tenants.IndexOf(_tenants.Single(t => t.Id == TenantId.Parse(tenantId, null)));
            _tenants[index] = _tenants[index] with { Status = status };
        }
    }

    public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken)
    {
        lock (_tenants)
        {
            return Task.FromResult<IReadOnlyList<TenantInfo>>(
                [.. _tenants.OrderBy(t => t.Id.Value)]);
        }
    }

    public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken)
    {
        lock (_tenants)
        {
            return Task.FromResult(_tenants.FirstOrDefault(t => t.Id == tenantId));
        }
    }
}
