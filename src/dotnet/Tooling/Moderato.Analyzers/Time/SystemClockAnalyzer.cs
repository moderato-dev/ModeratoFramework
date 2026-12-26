using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Time;

/// <summary>
/// MOD0301: <c>DateTime.Now/UtcNow/Today</c> and <c>DateTimeOffset.Now/UtcNow</c>; time comes from <c>TimeProvider</c>.
/// Code fix (Moderato.Analyzers.CodeFixes) when a <c>TimeProvider</c> is in scope.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SystemClockAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.SystemClock);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var dateTimeOffset = start.Compilation.GetTypeByMetadataName("System.DateTimeOffset");
            start.RegisterOperationAction(c => Analyze(c, dateTimeOffset), OperationKind.PropertyReference);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol? dateTimeOffset)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        var property = reference.Property;
        if (!property.IsStatic || !ReadsClock(property, dateTimeOffset) || reference.Parent is INameOfOperation)
            return;

        var display = property.ContainingType.Name + "." + property.Name;
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.SystemClock, reference.Syntax.GetLocation(), display));
    }

    private static bool ReadsClock(IPropertySymbol property, INamedTypeSymbol? dateTimeOffset) =>
        property.ContainingType.SpecialType == SpecialType.System_DateTime
            ? property.Name is "Now" or "UtcNow" or "Today"
            : SymbolEqualityComparer.Default.Equals(
                property.ContainingType,
                dateTimeOffset) && property.Name is "Now" or "UtcNow";
}
