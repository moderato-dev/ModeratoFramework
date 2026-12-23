using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Architecture;

/// <summary>
/// MOD0505: <c>ArgumentNullException</c> (thrown or <c>ThrowIfNull</c>) in the domain or application of a module. Exempt:
/// the methods through which a message or job input comes in (<c>IIntegrationEventHandler&lt;T&gt;</c>,
/// <c>IJob&lt;T&gt;</c>).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class InnerNullGuardAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] InputInterfaces =
    [
        "Moderato.Messaging.Abstractions.IIntegrationEventHandler`1",
        "Moderato.Jobs.Abstractions.IJob`1",
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.InnerNullGuard);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (ModuleAssembly.TryParse(start.Compilation.AssemblyName)?.Layer is not (
                ModuleLayer.DomainShared
                or ModuleLayer.Domain
                or ModuleLayer.ApplicationContracts
                or ModuleLayer.Application))
                return;

            var exception = start.Compilation.GetTypeByMetadataName("System.ArgumentNullException");
            if (exception is null)
                return;

            var inputs = InputInterfaces.Select(start.Compilation.GetTypeByMetadataName)
                .OfType<INamedTypeSymbol>()
                .ToImmutableArray();
            start.RegisterOperationAction(
                operation => Analyze(operation, exception, inputs),
                OperationKind.Invocation,
                OperationKind.ObjectCreation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context,
        INamedTypeSymbol exception,
        ImmutableArray<INamedTypeSymbol> inputs)
    {
        var isGuard = context.Operation switch
        {
            IInvocationOperation call => call.TargetMethod.Name == "ThrowIfNull"
                && SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, exception),
            IObjectCreationOperation creation => SymbolEqualityComparer.Default.Equals(creation.Type, exception),
            _ => false,
        };
        if (!isGuard || ReceivesInput(context.ContainingSymbol, inputs))
            return;

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.InnerNullGuard,
            context.Operation.Syntax.GetLocation(),
            context.ContainingSymbol.ContainingType?.Name ?? context.ContainingSymbol.Name));
    }

    private static bool ReceivesInput(ISymbol member, ImmutableArray<INamedTypeSymbol> inputs) =>
        member is IMethodSymbol { ContainingType: { } type } method
        && type.AllInterfaces
            .Where(i => inputs.Contains(i.OriginalDefinition, SymbolEqualityComparer.Default))
            .SelectMany(i => i.GetMembers())
            .Any(input => SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(input), method));
}
