using Moderato.Jobs.Abstractions;
using System.Diagnostics.CodeAnalysis;

namespace Moderato.Jobs;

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

    public IReadOnlyList<string> JobNames { get; }

    public IReadOnlyList<RecurringDeclaration> Recurring { get; }

    public IReadOnlySet<string> ModuleNames { get; }

    public bool TryGetByName(string name, [NotNullWhen(true)] out JobRegistration? registration) =>
        _byName.TryGetValue(name, out registration);

    public JobRegistration GetByArgs(Type argsType) =>
        _byArgs.TryGetValue(argsType, out var registration)
            ? registration
            : throw new InvalidOperationException(
                $"No job is registered for {argsType.Name}; register it with AddJob in the AddJobs of its module.");
}
