using System.Reflection;
using System.Runtime.CompilerServices;

namespace Moderato.Testing.Architecture;

/// <summary>
/// The convention tests of one module (<c>dotnet-testing</c> skill, <c>convention-tests.md</c>). Call it from the
/// module's test project with the module's assemblies; every rule is one method that fails with one xUnit failure
/// listing <em>all</em> offenders, and returns this object to chain: <c>ModuleConventions.For(module =&gt;
/// module.Domain(typeof(Account).Assembly).Application(typeof(OpenAccountHandler).Assembly))
/// .DomainIsPure().HandlersTakeCancellationToken();</c>
/// </summary>
/// <remarks>
/// Reflection only; no architecture-test library (ADR-0012). Rules the analyzers own (<c>DateTime.Now</c>,
/// sealed-record errors, <c>CA2016</c>, own layer direction) are not repeated here; booleans, <c>IQueryable</c> and
/// reference rules are, as a safety net for projects that opt out of the analyzers.
/// </remarks>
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
