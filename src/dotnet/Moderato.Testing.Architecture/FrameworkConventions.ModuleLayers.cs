using System.Reflection;
using System.Runtime.CompilerServices;

namespace Moderato.Testing.Architecture;

public static partial class FrameworkConventions
{
    private const string ModuleLayersRule =
        "The layers of a module in one project see only the layers inside them (ADR-0012).";

    private const string ModuleItself = "the module itself";

    private const string Infrastructure = "Infrastructure";

    private static readonly Dictionary<string, string[]> InnerLayers = new(StringComparer.Ordinal)
    {
        ["Domain"] = [],
        ["Application"] = ["Domain"],
        [Infrastructure] = ["Domain", "Application"],
        ["Api"] = ["Domain", "Application"],
        [ModuleItself] = ["Domain", "Application", Infrastructure, "Api"],
    };

    private static readonly string[] DatabaseProviders =
    [
        "Microsoft.EntityFrameworkCore.SqlServer",
        "Microsoft.EntityFrameworkCore.Sqlite",
        "Microsoft.EntityFrameworkCore.Cosmos",
        "Microsoft.Data.SqlClient",
        "Microsoft.Data.Sqlite",
        "Npgsql",
        "Pomelo.EntityFrameworkCore",
        "MySql",
        "Oracle",
    ];

    /// <summary>
    /// Rule: a module that keeps its layers in one project keeps them apart by namespace:
    /// <c>&lt;Assembly&gt;.Domain</c>, <c>.Application</c>, <c>.Infrastructure</c> and <c>.Api</c>, only the ones it
    /// needs. Domain sees no other layer,
    /// Application sees Domain, Infrastructure and Api see Application and Domain, never each other. The types in the
    /// assembly's own namespace (the module class, its registration) see every layer; no layer sees them. Only
    /// Infrastructure uses the database provider (e.g. <c>Microsoft.EntityFrameworkCore.SqlServer</c>). Method bodies
    /// count too. A module without a layer namespace has nothing to keep apart and passes.
    /// </summary>
    /// <param name="module">The module's assembly, e.g. <c>Moderato.Modules.Audit</c>.</param>
    public static void ModuleLayersPointInwards(Assembly module)
    {
        ArgumentNullException.ThrowIfNull(module);
        var root = module.GetName().Name!;
        var types = module.GetTypes().Where(type => !IsHelperOfTheCompiler(TypeUsage.Outermost(type))).ToList();
        var hasLayers = types.Select(type => LayerOf(type, root)).Any(
            layer => layer != ModuleItself && InnerLayers.ContainsKey(layer));
        if (!hasLayers)
            return;

        Convention.Require(ModuleLayersRule, types.SelectMany(type => LayerOffenders(type, module, root)));
    }

    private static IEnumerable<string> LayerOffenders(Type type, Assembly module, string root)
    {
        var self = TypeUsage.Outermost(type);
        var layer = LayerOf(self, root);
        if (!InnerLayers.TryGetValue(layer, out var visible))
        {
            yield return $"{self.FullName}: {layer} is not a layer (Domain, Application, Infrastructure, Api)";
            yield break;
        }

        foreach (var used in TypeUsage.Of(type).Select(TypeUsage.Outermost).Distinct())
        {
            if (IsHelperOfTheCompiler(used))
                continue;

            if (used.Assembly == module)
            {
                var target = LayerOf(used, root);
                if (target != layer && !visible.Contains(target, StringComparer.Ordinal))
                    yield return $"{self.FullName} uses {used.FullName}: {layer} does not see {target}";
            }
            else if (layer != Infrastructure && IsDatabaseProvider(used.Assembly))
            {
                yield return $"{self.FullName} uses {used.FullName}: only Infrastructure uses the database provider";
            }
        }
    }

    private static string LayerOf(Type type, string root) =>
        type.Namespace is { } name && name.StartsWith($"{root}.", StringComparison.Ordinal)
            ? name[(root.Length + 1)..].Split('.')[0]
            : ModuleItself;

    // E.g. the list behind a collection expression: one per assembly, outside every namespace.
    private static bool IsHelperOfTheCompiler(Type type) =>
        type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) || type.Name[0] == '<';

    private static bool IsDatabaseProvider(Assembly assembly) =>
        DatabaseProviders.Any(
            provider => assembly.GetName().Name!.StartsWith(provider, StringComparison.Ordinal));
}
