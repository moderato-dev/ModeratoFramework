using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Architecture;

/// <summary>Compilation-level reference rules for module projects (<see cref="ModuleAssembly"/>), on everything the
/// compiler sees, including transitive references: MOD0501 own-module layer direction; MOD0502 other modules only via
/// Application.Contracts (their Domain.Shared only as a reference of that Application.Contracts), framework modules only
/// via their .Contracts and the audit module never (ADR-0004); MOD0503
/// Domain(.Shared) only BCL-only assemblies; MOD0504 Domain.Shared without Moderato.Domain.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LayerReferenceAnalyzer : DiagnosticAnalyzer
{
    private static readonly ImmutableDictionary<ModuleLayer, ImmutableHashSet<ModuleLayer>> AllowedInModule =
        new Dictionary<ModuleLayer, ImmutableHashSet<ModuleLayer>>
        {
            [ModuleLayer.DomainShared] = [],
            [ModuleLayer.Domain] = [ModuleLayer.DomainShared],
            [ModuleLayer.ApplicationContracts] = [ModuleLayer.DomainShared],
            [ModuleLayer.Application] = [
                ModuleLayer.DomainShared,
                ModuleLayer.Domain,
                ModuleLayer.ApplicationContracts
            ],
            [ModuleLayer.Infrastructure] =
            [
                ModuleLayer.DomainShared, ModuleLayer.Domain, ModuleLayer.ApplicationContracts, ModuleLayer.Application,
                ModuleLayer.Infrastructure,
            ],
            [ModuleLayer.Api] = [
                ModuleLayer.DomainShared,
                ModuleLayer.Domain,
                ModuleLayer.ApplicationContracts,
                ModuleLayer.Application
            ],
            [ModuleLayer.Module] =
            [
                ModuleLayer.DomainShared, ModuleLayer.Domain, ModuleLayer.ApplicationContracts, ModuleLayer.Application,
                ModuleLayer.Infrastructure, ModuleLayer.Api, ModuleLayer.Module,
            ],
        }.ToImmutableDictionary();

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.LayerReference,
        Descriptors.ModuleReference,
        Descriptors.DomainReference,
        Descriptors.DomainSharedSeesDomain);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationAction(Analyze);
    }

    private static void Analyze(CompilationAnalysisContext context)
    {
        if (ModuleAssembly.TryParse(context.Compilation.AssemblyName) is not { } self)
            return;

        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(
            BclOnlyReferences.OptionKey,
            out var option);
        var bclOnly = BclOnlyReferences.FromOption(option);
        var references = context.Compilation.SourceModule.ReferencedAssemblySymbols;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var reference in references)
        {
            var name = reference.Identity.Name;
            if (!seen.Add(name))
                continue;

            if (ModuleAssembly.TryParse(name) is { } target)
            {
                CheckModuleReference(context, self, target, references);
                continue;
            }

            if (FrameworkModuleReferences.IsForbidden(name))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.ModuleReference,
                        Location.None,
                        self.Name,
                        name,
                        FrameworkModuleReferences.ModuleOf(name)));
                continue;
            }

            if (self.Layer == ModuleLayer.DomainShared && name == "Moderato.Domain")
                context.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.DomainSharedSeesDomain, Location.None, self.Name));
            else if (self.Layer is ModuleLayer.Domain or ModuleLayer.DomainShared
                && !bclOnly.IsAllowed(
                    name,
                    BclOnlyReferences.IsSharedFramework(context.Compilation.GetMetadataReference(reference))))
                context.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.DomainReference, Location.None, self.Name, name));
        }
    }

    private static void CheckModuleReference(
        CompilationAnalysisContext context,
        ModuleAssembly self,
        ModuleAssembly target,
        ImmutableArray<IAssemblySymbol> references)
    {
        if (string.Equals(self.Module, target.Module, StringComparison.Ordinal))
        {
            if (!AllowedInModule[self.Layer].Contains(target.Layer))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LayerReference,
                    Location.None,
                    self.Name,
                    Display(self.Layer),
                    target.Name,
                    Display(target.Layer)));
            }

            return;
        }

        if (target.Layer == ModuleLayer.ApplicationContracts
            || (target.Layer == ModuleLayer.DomainShared && IsReferencedByContracts(target, references)))
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(Descriptors.ModuleReference, Location.None, self.Name, target.Name, target.Module));
    }

    private static bool IsReferencedByContracts(ModuleAssembly shared, ImmutableArray<IAssemblySymbol> references)
    {
        foreach (var reference in references)
        {
            if (ModuleAssembly.TryParse(
                reference.Identity.Name) is not { Layer: ModuleLayer.ApplicationContracts } contracts
                || !string.Equals(contracts.Module, shared.Module, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var module in reference.Modules)
            {
                foreach (var identity in module.ReferencedAssemblies)
                {
                    if (string.Equals(identity.Name, shared.Name, StringComparison.Ordinal))
                        return true;
                }
            }
        }

        return false;
    }

    private static string Display(ModuleLayer layer) => layer switch
    {
        ModuleLayer.DomainShared => "Domain.Shared",
        ModuleLayer.ApplicationContracts => "Application.Contracts",
        _ => layer.ToString(),
    };
}
