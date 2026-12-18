using Moderato.Jobs.Abstractions;
using System.Diagnostics.CodeAnalysis;

namespace Moderato.Jobs;

/// <summary>All jobs and recurring declarations of the host, by name and by arguments type.</summary>
internal sealed class JobRegistry : IJobRegistry
{
    private readonly Dictionary<string, JobRegistration> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, JobRegistration> _byArgs = [];

    public JobRegistry(IEnumerable<ModuleJobs> modules)
    {
        var list = modules.ToList();
        foreach (var job in list.SelectMany(m => m.Jobs))
        {
            _byName.Add(job.Name, job);
            _byArgs.Add(job.ArgsType, job);
        }

        JobNames = [.. list.SelectMany(m => m.Jobs).Select(job => job.Name)];

        Recurring = [.. list.SelectMany(m => m.Recurring)];
        ModuleNames = list.Select(m => m.ModuleName).ToHashSet(StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> JobNames { get; }

    /// <summary>The recurring declarations of all modules.</summary>
    public IReadOnlyList<RecurringDeclaration> Recurring { get; }

    /// <summary>The modules that added jobs in this host: they own every recurring ID with their prefix.</summary>
    public IReadOnlySet<string> ModuleNames { get; }

    public bool TryGetByName(string name, [NotNullWhen(true)] out JobRegistration? registration) =>
        _byName.TryGetValue(name, out registration);

    public JobRegistration GetByArgs(Type argsType) =>
        _byArgs.TryGetValue(argsType, out var registration)
            ? registration
            : throw new InvalidOperationException(
                $"No job is registered for {argsType.Name}; register it with AddJob in the AddJobs of its module.");
}
