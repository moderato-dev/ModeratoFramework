using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Results;

/// <summary>MOD0106: a type deriving from <c>DomainError</c> is not a sealed record.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainErrorShapeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.DomainErrorNotSealedRecord);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var symbols = ResultSymbols.Create(start.Compilation);
            if (symbols.DomainError is null)
                return;

            start.RegisterSymbolAction(c => Analyze(c, symbols), SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, ResultSymbols symbols)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || !symbols.DerivesFromDomainError(type) || (type.IsRecord && type.IsSealed))
            return;

        if (!type.Locations.IsDefaultOrEmpty)
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.DomainErrorNotSealedRecord, type.Locations[0], type.Name));
    }
}
