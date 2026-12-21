using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Moderato.Analyzers.Architecture;

namespace Moderato.Analyzers.DataAccess;

/// <summary>
/// MOD0401: <c>IQueryable</c>/<c>IQueryable&lt;T&gt;</c> (or a type implementing it, such as <c>DbSet&lt;T&gt;</c>;
/// also nested in <c>Task&lt;…&gt;</c>, <c>Func&lt;…&gt;</c>, arrays) as return, parameter, property or field type of a
/// non-private member of: a type named <c>*Repository</c>; an interface in <c>&lt;Module&gt;.Domain</c> (ports); a
/// public type in <c>&lt;Module&gt;.Application.Contracts</c>. Overrides and interface implementations are reported at
/// their declaration.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QueryableExposureAnalyzer : DiagnosticAnalyzer
{
    private const int MaxTypeDepth = 8;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.QueryableExposed);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var queryable = start.Compilation.GetTypeByMetadataName("System.Linq.IQueryable");
            if (queryable is null)
                return;

            var queryableOfT = start.Compilation.GetTypeByMetadataName("System.Linq.IQueryable`1");
            var layer = ModuleAssembly.TryParse(start.Compilation.AssemblyName)?.Layer;
            var analysis = new Analysis(queryable, queryableOfT, layer);
            start.RegisterSymbolAction(analysis.Analyze, SymbolKind.Method, SymbolKind.Property, SymbolKind.Field);
        });
    }

    private sealed class Analysis(
        INamedTypeSymbol queryable,
        INamedTypeSymbol? queryableOfT,
        ModuleLayer? layer
    )
    {
        public void Analyze(SymbolAnalysisContext context)
        {
            var member = context.Symbol;
            if (member.DeclaredAccessibility == Accessibility.Private || member.IsImplicitlyDeclared
                || member.IsOverride
                || member.Locations.IsDefaultOrEmpty || IsInterfaceImplementation(member)
                || Describe(member) is not { } where)
            {
                return;
            }

            var exposes = member switch
            {
                IMethodSymbol { MethodKind: MethodKind.Ordinary } method =>
                    Exposes(method.ReturnType, 0) || method.Parameters.Any(p => Exposes(p.Type, 0)),
                IPropertySymbol property => Exposes(property.Type, 0) || property.Parameters.Any(
                    p => Exposes(p.Type, 0)),
                IFieldSymbol field => Exposes(field.Type, 0),
                _ => false,
            };

            if (exposes)
                context.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.QueryableExposed, member.Locations[0], member.Name, where));
        }

        private string? Describe(ISymbol member)
        {
            var type = member.ContainingType;
            if (type is null)
                return null;

            if (type.Name.EndsWith("Repository", StringComparison.Ordinal))
                return "a repository";

            if (layer == ModuleLayer.Domain && type.TypeKind == TypeKind.Interface)
                return "a domain port";

            if (layer == ModuleLayer.ApplicationContracts && IsPublicApi(member))
                return "a public contract";

            return null;
        }

        private static bool IsPublicApi(ISymbol member)
        {
            if (member.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected
                or Accessibility.ProtectedOrInternal))
                return false;

            for (var type = member.ContainingType; type is not null; type = type.ContainingType)
            {
                if (type.DeclaredAccessibility != Accessibility.Public)
                    return false;
            }

            return true;
        }

        private static bool IsInterfaceImplementation(ISymbol member)
        {
            switch (member)
            {
                case IMethodSymbol { ExplicitInterfaceImplementations.IsEmpty: false }:
                case IPropertySymbol { ExplicitInterfaceImplementations.IsEmpty: false }:
                    return true;
            }

            var type = member.ContainingType;
            if (type is null || type.TypeKind == TypeKind.Interface)
                return false;

            foreach (var contract in type.AllInterfaces)
            {
                foreach (var candidate in contract.GetMembers(member.Name))
                {
                    if (SymbolEqualityComparer.Default.Equals(
                        type.FindImplementationForInterfaceMember(candidate),
                        member))
                        return true;
                }
            }

            return false;
        }

        private bool Exposes(ITypeSymbol type, int depth)
        {
            if (depth > MaxTypeDepth)
                return false;

            if (IsQueryable(type))
                return true;

            foreach (var implemented in type.AllInterfaces)
            {
                if (IsQueryable(implemented))
                    return true;
            }

            return type switch
            {
                IArrayTypeSymbol array => Exposes(array.ElementType, depth + 1),
                INamedTypeSymbol named => named.TypeArguments.Any(argument => Exposes(argument, depth + 1)),
                _ => false,
            };
        }

        private bool IsQueryable(ITypeSymbol type) =>
            SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, queryable)
            || (queryableOfT is not null && SymbolEqualityComparer.Default.Equals(
                type.OriginalDefinition,
                queryableOfT));
    }
}
