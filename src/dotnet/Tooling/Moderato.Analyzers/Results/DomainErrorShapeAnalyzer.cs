using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Results;

/// <summary>
/// MOD0106: a type deriving from <c>DomainError</c> is not a sealed record. MOD0107: it derives from no error kind
/// (test projects are exempt). Moderato.Results itself declares the abstract kinds, so it is exempt from both.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainErrorShapeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.DomainErrorNotSealedRecord, Descriptors.DomainErrorWithoutKind);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var symbols = ResultSymbols.Create(start.Compilation);
            if (symbols.DomainError is null || CompilationKinds.IsResultsPackage(start.Compilation))
                return;

            var isKindRequired = !CompilationKinds.IsTestProject(start.Compilation);
            start.RegisterSymbolAction(c => Analyze(c, symbols, isKindRequired), SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, ResultSymbols symbols, bool isKindRequired)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.Locations.IsDefaultOrEmpty || !symbols.DerivesFromDomainError(type))
            return;

        if (!type.IsRecord || !type.IsSealed)
            context.ReportDiagnostic(
                Diagnostic.Create(Descriptors.DomainErrorNotSealedRecord, type.Locations[0], type.Name));
        else if (isKindRequired && !symbols.DerivesFromErrorKind(type))
            context.ReportDiagnostic(
                Diagnostic.Create(Descriptors.DomainErrorWithoutKind, type.Locations[0], type.Name));
    }
}
