using System.Reflection;
using System.Runtime.CompilerServices;

namespace Moderato.Testing.Architecture;

/// <summary>The convention tests of one module, called from its test project (<c>dotnet-testing</c> skill,
/// <c>convention-tests.md</c>). Every rule is one method: it fails once with all offenders, and returns this object to
/// chain.</summary>
public sealed partial class ModuleConventions
{
    private readonly ModuleAssemblies _assemblies;

    private ModuleConventions(ModuleAssemblies assemblies) => _assemblies = assemblies;

    /// <summary>Creates the conventions of a module from its assemblies.</summary>
    /// <param name="configure">Names the module's assemblies per layer.</param>
    /// <returns>The conventions to check.</returns>
    public static ModuleConventions For(Action<ModuleAssemblies> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var assemblies = new ModuleAssemblies();
        configure(assemblies);
        return new ModuleConventions(assemblies);
    }

    private static List<Assembly> Need(List<Assembly> assemblies, string layer, string rule) =>
        assemblies.Count > 0 ? assemblies : throw new InvalidOperationException(Convention.Needs(layer, rule));

    private static List<Assembly> NeedAny(List<Assembly> assemblies, string rule) =>
        assemblies.Count > 0
            ? assemblies
            : throw new InvalidOperationException(
                $"{rule} needs at least one module assembly: configure it with ModuleConventions.For(module => "
                + "module.Domain(...)).");

    private static IEnumerable<Type> TypesOf(IEnumerable<Assembly> assemblies) =>
        assemblies.SelectMany(assembly => assembly.GetTypes()).Where(
            type => !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false));

    private static string Describe(Type type) => type.FullName ?? type.Name;
}
