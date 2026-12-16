using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Time;

/// <summary>
/// MOD0302: <c>TimeProvider.System</c> in a test project. Tests share the fixture's fake clock; mixing it with the real clock
/// makes a test depend on the calendar. Production code is not checked: the host registers the real clock there.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestSystemClockAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.TestSystemClock);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (!CompilationKinds.IsTestProject(start.Compilation))
                return;

            var timeProvider = start.Compilation.GetTypeByMetadataName("System.TimeProvider");
            if (timeProvider is null)
                return;

            start.RegisterOperationAction(c => Analyze(c, timeProvider), OperationKind.PropertyReference);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol timeProvider)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        var property = reference.Property;
        if (!property.IsStatic
            || property.Name != "System"
            || !SymbolEqualityComparer.Default.Equals(property.ContainingType, timeProvider)
            || reference.Parent is INameOfOperation)
            return;

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.TestSystemClock, reference.Syntax.GetLocation()));
    }
}
