// Test stand-in for rules the .NET analyzers own: analyzer-authoring rules for shipped analyzers do not apply.
#pragma warning disable RS1029, RS1036, RS1038, RS1041, RS2008

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Raises CA1815 on every struct, CA2225 on every conversion operator and CA1034 on every public nested type, where the
/// .NET analyzers report them, so the suppressors can be tested without loading the SDK's analyzer assembly.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class NetAnalyzersStandIn : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ValueTypeEquality = new(
        "CA1815",
        "Override equals on value types",
        "{0} should override Equals",
        "Performance",
        DiagnosticSeverity.Warning,
        true);

    public static readonly DiagnosticDescriptor NamedAlternate = new(
        "CA2225",
        "Operator overloads have named alternates",
        "Provide a named alternate for {0}",
        "Usage",
        DiagnosticSeverity.Warning,
        true);

    public static readonly DiagnosticDescriptor NestedVisibleType = new(
        "CA1034",
        "Nested types should not be visible",
        "Do not nest type {0}",
        "Design",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(ValueTypeEquality, NamedAlternate, NestedVisibleType);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(
            c =>
            {
                if (c.Symbol is INamedTypeSymbol { TypeKind: TypeKind.Struct, IsRecord: false } type)
                    c.ReportDiagnostic(Diagnostic.Create(ValueTypeEquality, type.Locations[0], type.Name));
                if (c.Symbol is INamedTypeSymbol
                    {
                        ContainingType: not null,
                        DeclaredAccessibility: Accessibility.Public
                    } nested)
                    c.ReportDiagnostic(Diagnostic.Create(NestedVisibleType, nested.Locations[0], nested.Name));
            },
            SymbolKind.NamedType);
        context.RegisterSymbolAction(
            c =>
            {
                if (c.Symbol is IMethodSymbol { MethodKind: MethodKind.Conversion } method)
                    c.ReportDiagnostic(Diagnostic.Create(NamedAlternate, method.Locations[0], method.Name));
            },
            SymbolKind.Method);
    }
}
