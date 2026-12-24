using System.Reflection;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string BclOnlyRule = "Domain and Domain.Shared only see BCL-only assemblies (ADR-0012).";
    private const string ContractsOnlyRule =
        "A module references another module only through its Application.Contracts.";

    private static readonly HashSet<string> BclOnlyNames = new(StringComparer.Ordinal)
    {
        "mscorlib",
        "netstandard",
        "System",
        "WindowsBase",
        "Microsoft.CSharp",
        "Microsoft.VisualBasic",
        "Moderato.Results",
        "Moderato.StronglyTypedValues",
        "Moderato.StronglyTypedValues.Generators",
        "Moderato.Contracts",
        "Moderato.Localization.Generators",
        "Moderato.Domain",
        "Moderato.Layer.Domain.Shared",
        "Moderato.Layer.Domain",
        "Moderato.Layer.Contracts",
    };

    private static readonly string[] BclOnlyPrefixes =
        ["System.", "Microsoft.VisualBasic.", "Microsoft.Win32.", "Microsoft.Bcl."];

    /// <summary>Rule: a module references another module only through that module's <c>Application.Contracts</c> (its
    /// <c>Domain.Shared</c> only next to them), a framework module only through its <c>.Contracts</c>, the audit module
    /// never. Checks the direct assembly references of every configured assembly.
    /// Also enforced while typing by analyzer MOD0502.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions ModulesReferenceOnlyContracts()
    {
        var assemblies = NeedAny([.. _assemblies.All], ContractsOnlyRule);
        var offenders = new List<string>();

        foreach (var assembly in assemblies)
        {
            var self = ParseOwn(assembly);
            var references = assembly.GetReferencedAssemblies();
            foreach (var reference in references)
            {
                if (IsForbiddenFrameworkModule(reference.Name))
                {
                    offenders.Add(
                        $"{self.Name} references {reference.Name}; a framework module may only be used through its "
                        + ".Contracts, the audit module not at all: audit through Moderato.Auditing (ADR-0004)");
                    continue;
                }

                if (ModuleAssemblyName.TryParse(reference.Name) is not { } target
                    || string.Equals(target.Module, self.Module, StringComparison.Ordinal))
                {
                    continue;
                }

                var isContracts = target.Layer == ModuleLayer.ApplicationContracts;
                var isSharedNextToContracts = target.Layer == ModuleLayer.DomainShared
                    && references.Any(other => ModuleAssemblyName.TryParse(
                        other.Name) is { Layer: ModuleLayer.ApplicationContracts } contracts
                        && string.Equals(contracts.Module, target.Module, StringComparison.Ordinal));

                if (!isContracts && !isSharedNextToContracts)
                    offenders.Add(
                        $"{self.Name} references {target.Name}; module {target.Module} may only be used through "
                        + $"{target.Module}.Application.Contracts");
            }
        }

        Convention.Require(ContractsOnlyRule, offenders);
        return this;
    }

    /// <summary>Rule: Domain and Domain.Shared reference only BCL-only assemblies (no EF Core, ASP.NET Core,
    /// infrastructure), Domain.Shared not even <c>Moderato.Domain</c>, and neither sees a layer above it. Also enforced
    /// while typing by analyzers MOD0503/MOD0504.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions DomainIsPure()
    {
        var assemblies = NeedAny([.. _assemblies.DomainSharedAssemblies, .. _assemblies.DomainAssemblies], BclOnlyRule);
        var offenders = new List<string>();

        foreach (var assembly in assemblies)
        {
            var self = ParseOwn(assembly);
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                var name = reference.Name ?? string.Empty;
                if (ModuleAssemblyName.TryParse(name) is { } target)
                {
                    var sameModule = string.Equals(target.Module, self.Module, StringComparison.Ordinal);
                    if (sameModule && !(self.Layer == ModuleLayer.Domain && target.Layer == ModuleLayer.DomainShared))
                        offenders.Add(
                            $"{self.Name} references {name}: a {Display(self.Layer)} project does not see that layer "
                            + "of its module");

                    continue;
                }

                if (self.Layer == ModuleLayer.DomainShared && name == "Moderato.Domain")
                    offenders.Add($"{self.Name} references {name}: Domain.Shared does not see Moderato.Domain");
                else if (!IsBclOnly(name))
                    offenders.Add($"{self.Name} references {name}: not a BCL-only assembly");
            }
        }

        Convention.Require(BclOnlyRule, offenders);
        return this;
    }

    // The same rule as FrameworkModuleReferences in Moderato.Analyzers: change both together.
    private static bool IsForbiddenFrameworkModule(string? name) =>
        name is not null
        && name.StartsWith("Moderato.Modules.", StringComparison.Ordinal)
        && (name.Split('.')[2] == "Audit"
            || !name.EndsWith(".Contracts", StringComparison.Ordinal));

    private bool IsBclOnly(string name) =>
        BclOnlyNames.Contains(name)
        || IsPrimitives(name)
        || BclOnlyPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
        || _assemblies.AllowedDomainReferences.Any(allowed => Matches(allowed, name));

    // Every family's .Primitives package is level 0 (ADR-0042): a new family needs no list change.
    private static bool IsPrimitives(string name) =>
        name.StartsWith("Moderato.", StringComparison.Ordinal) && name.EndsWith(
            ".Primitives",
            StringComparison.Ordinal);

    private static bool Matches(string allowed, string name) =>
        allowed is [.., '*']
            ? name.StartsWith(allowed[..^1], StringComparison.Ordinal)
            : string.Equals(allowed, name, StringComparison.Ordinal);

    private static ModuleAssemblyName ParseOwn(Assembly assembly) =>
        ModuleAssemblyName.TryParse(assembly.GetName().Name)
        ?? throw new InvalidOperationException(
            $"{assembly.GetName().Name} is not named like a module project (<Module>.Domain, .Domain.Shared, "
            + ".Application, .Application.Contracts, .Infrastructure.<Adapter>, .Api, .Module).");

    private static string Display(ModuleLayer layer) => layer switch
    {
        ModuleLayer.DomainShared => "Domain.Shared",
        ModuleLayer.ApplicationContracts => "Application.Contracts",
        _ => layer.ToString(),
    };
}
