using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Jobs.Contract;

public sealed record ProbeArgs(string Key);

public sealed record HostTickArgs;

public sealed record TenantTickArgs;

/// <summary>Records what a contract job saw, then runs <see cref="ContractProbe.Script"/>.</summary>
public sealed class ProbeJob(ContractProbe probe, IServiceProvider scope) : IJob<ProbeArgs>
{
    public Task ExecuteAsync(ProbeArgs args, JobContext context, CancellationToken cancellationToken)
    {
        var run = probe.Record(args.Key, context, scope);
        probe.AddEffect(args.Key);
        return probe.Script(run, cancellationToken);
    }
}

public sealed class HostTickJob(ContractProbe probe, IServiceProvider scope) : IJob<HostTickArgs>
{
    public Task ExecuteAsync(HostTickArgs args, JobContext context, CancellationToken cancellationToken) =>
        probe.Script(probe.Record(key: null, context, scope), cancellationToken);
}

public sealed class TenantTickJob(ContractProbe probe, IServiceProvider scope) : IJob<TenantTickArgs>
{
    public Task ExecuteAsync(TenantTickArgs args, JobContext context, CancellationToken cancellationToken) =>
        probe.Script(probe.Record(key: null, context, scope), cancellationToken);
}

/// <summary>What the contract jobs saw, the idempotent effects they had, and what they do (succeed unless scripted).</summary>
public sealed class ContractProbe
{
    private readonly List<ContractRun> _runs = [];
    private readonly HashSet<string> _effects = new(StringComparer.Ordinal);

    public Func<ContractRun, CancellationToken, Task> Script { get; set; } = (_, _) => Task.CompletedTask;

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
        var run = new ContractRun(
            key,
            context,
            scope,
            scope.GetRequiredService<ITenantContext>().TenantId,
            scope.GetRequiredService<ICurrentUser>().UserId,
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
    string Culture,
    string UICulture,
    string? AuditKey,
    AuditScopeId? AuditParentId,
    ActivityTraceId? TraceId);

/// <summary>A tenant catalog the tests change while the host runs.</summary>
public sealed class ContractTenants : ITenantCatalog
{
    private readonly Collection<TenantInfo> _tenants = [new(new TenantId("acme"), "Acme"), new(new TenantId("globex"), "Globex")];

    public void Add(string tenantId)
    {
        lock (_tenants)
        {
            _tenants.Add(new TenantInfo(new TenantId(tenantId), tenantId));
        }
    }

    public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken)
    {
        lock (_tenants)
        {
            return Task.FromResult<IReadOnlyList<TenantInfo>>([.. _tenants.OrderBy(t => t.Id.Value, StringComparer.Ordinal)]);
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
