using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging;

namespace Moderato.Testing.Architecture;

/// <summary>Convention tests of the app's hosts.</summary>
public static class HostConventions
{
    private const string MigrationsRule =
        "The host loads no migrations: FluentMigrator and the *.Migrations assemblies run in the app's Migrator "
        + "(ADR-0005).";

    /// <summary>Rule: the host loads neither FluentMigrator nor a migrations assembly, directly, through a module or in
    /// its <c>.deps.json</c>. Each offender shows the reference path from the host.</summary>
    /// <param name="hostAssembly">The host (<c>typeof(Program).Assembly</c>).</param>
    public static void HostLoadsNoMigrations(Assembly hostAssembly)
    {
        ArgumentNullException.ThrowIfNull(hostAssembly);
        var context = AssemblyLoadContext.GetLoadContext(hostAssembly) ?? AssemblyLoadContext.Default;
        var root = hostAssembly.GetName().Name!;
        var paths = new Dictionary<string, string>(StringComparer.Ordinal) { [root] = root };
        var queue = new Queue<Assembly>([hostAssembly]);
        var offenders = new List<string>();

        while (queue.TryDequeue(out var assembly))
        {
            var path = paths[assembly.GetName().Name!];
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                var name = reference.Name;
                if (name is null || paths.ContainsKey(name))
                    continue;

                var referencePath = $"{path} -> {name}";
                paths[name] = referencePath;
                if (IsMigrations(name))
                    offenders.Add(referencePath);
                if (IsPlatform(name))
                    continue;

                var loaded = TryLoad(context, reference);
                if (loaded is not null)
                    queue.Enqueue(loaded);
            }
        }

        offenders.AddRange(DepsFileOffenders(hostAssembly));
        Convention.Require(MigrationsRule, offenders);
    }

    /// <summary>Rule (ADR-0044): every subscription and job a host declares runs in at least one of the app's hosts.
    /// Build each host as deployed, with its own settings, e.g. <c>Program.CreateBuilder(args).Build().Services</c>;
    /// nothing connects.</summary>
    /// <param name="hosts">The built service providers of every host of the app.</param>
    public static void EverySubscriptionAndJobHasAHost(params IEnumerable<IServiceProvider> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        var all = hosts.ToList();
        if (all.Count == 0)
        {
            throw new ArgumentException(
                "Pass the built service provider of every host of the app: with no host nothing is checked.",
                nameof(hosts));
        }

        var subscriptions = all.Select(host => (
            Declared: Subscriptions(host).ToList(),
            Receiving: host.GetService<MessageReceiving>() is { } receiving
                ? (receiving.IsEnabled, receiving.IsCrossProcess)
                : (false, false)));
        var jobs = all.Select(host => (
            Declared: Jobs(host).ToList(),
            Receiving: host.GetService<JobProcessing>() is { } processing
                ? (processing.IsEnabled, processing.IsCrossProcess)
                : (false, false)));
        Convention.Require(
            "Every subscription and job runs in at least one host: a host whose transport receives, or whose job "
            + "adapter processes, registers its module (ADR-0044).",
            [
                .. NotRun(subscriptions).Select(name => $"subscription {name}: no host receives it"),
                .. NotRun(jobs).Select(name => $"job {name}: no host processes it"),
            ]);
    }

    private static IEnumerable<string> Subscriptions(IServiceProvider host) =>
        host.GetService<IMessagingRegistry>()?.Subscriptions.Select(subscription => subscription.Name) ?? [];

    private static IEnumerable<string> Jobs(IServiceProvider host) => host.GetService<IJobRegistry>()?.JobNames ?? [];

    // Another host runs it only when both declare it and cross processes: in-process delivery and in-memory jobs never
    // leave the host that declares them.
    private static IEnumerable<string> NotRun(
        IEnumerable<(List<string> Declared, (bool IsEnabled, bool IsCrossProcess) Runs)> hosts)
    {
        var all = hosts.Select((host, index) => (Index: index, host.Declared, host.Runs)).ToList();
        return all
            .SelectMany(host => host.Declared.Select(name => (Host: host, Name: name)))
            .Where(item => !all.Any(other => other.Declared.Contains(item.Name, StringComparer.Ordinal)
                && other.Runs.IsEnabled
                && (other.Index == item.Host.Index || (item.Host.Runs.IsCrossProcess && other.Runs.IsCrossProcess))))
            .Select(item => item.Name)
            .Distinct(StringComparer.Ordinal);
    }

    private static IEnumerable<string> DepsFileOffenders(Assembly hostAssembly)
    {
        if (string.IsNullOrEmpty(hostAssembly.Location))
            yield break;

        var depsFile = Path.ChangeExtension(hostAssembly.Location, ".deps.json");
        if (!File.Exists(depsFile))
            yield break;

        using var document = JsonDocument.Parse(File.ReadAllText(depsFile));
        if (!document.RootElement.TryGetProperty("libraries", out var libraries))
            yield break;

        foreach (var library in libraries.EnumerateObject())
        {
            var name = library.Name.Split('/')[0];
            if (IsMigrations(name))
                yield return $"{Path.GetFileName(depsFile)} lists {name}";
        }
    }

    private static bool IsMigrations(string name) =>
        name.StartsWith("FluentMigrator", StringComparison.Ordinal) || name.EndsWith(
            ".Migrations",
            StringComparison.Ordinal);

    private static bool IsPlatform(string name) =>
        name is "mscorlib" or "netstandard"
        || name.StartsWith("System", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.", StringComparison.Ordinal);

    private static Assembly? TryLoad(AssemblyLoadContext context, AssemblyName reference)
    {
        try
        {
            return context.LoadFromAssemblyName(reference);
        }
        catch (FileNotFoundException)
        {
            return null;   // not deployed with the host: it cannot load it either
        }
    }
}
