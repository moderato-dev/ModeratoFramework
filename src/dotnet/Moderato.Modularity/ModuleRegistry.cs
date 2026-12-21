namespace Moderato.Modularity;

/// <summary>
/// Collects the modules while the host is built; registered as the <see cref="IModuleRegistry"/> singleton.
/// </summary>
internal sealed class ModuleRegistry : IModuleRegistry
{
    private readonly List<IModule> _modules = [];

    public IReadOnlyList<IModule> Modules => _modules;

    public void Add(IModule module)
    {
        if (!ModuleName.IsValid(module.Name))
        {
            throw new InvalidOperationException(
                $"Module {module.GetType().Name} has the name '{module.Name}', which is not camelCase "
                + $"({ModuleName.Pattern}).");
        }

        foreach (var installed in _modules)
        {
            if (installed.GetType() == module.GetType())
            {
                throw new InvalidOperationException(
                    $"Module {module.GetType().Name} ('{module.Name}') is added twice.");
            }

            if (string.Equals(installed.Name, module.Name, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Modules {installed.GetType().Name} and {module.GetType().Name} both use the name "
                    + $"'{module.Name}'.");
            }
        }

        _modules.Add(module);
    }
}
