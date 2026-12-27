using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.DataAccess;

/// <summary>MOD0803: an <c>ICommandHandler&lt;,&gt;</c> saves, or changes settings, and no
/// <c>IAuditScopeFactory.Begin(...)</c> comes before it in the method; a method without one counts the other methods of
/// the class. Only where <c>Moderato.Auditing.Abstractions</c> is referenced; test projects are exempt.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandAuditAnalyzer : DiagnosticAnalyzer
{
    private const string AuditScopes = "Moderato.Auditing.Abstractions.IAuditScopeFactory";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.CommandNotAudited);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var auditScopes = start.Compilation.GetTypeByMetadataName(AuditScopes);
            var handler = start.Compilation.GetTypeByMetadataName("Moderato.Contracts.ICommandHandler`2");
            if (auditScopes is null || handler is null || CompilationKinds.IsTestProject(start.Compilation))
                return;

            var saves = new SaveCalls(start.Compilation);
            start.RegisterSymbolStartAction(
                type =>
                {
                    if (IsCommandHandler((INamedTypeSymbol)type.Symbol, handler))
                        Analyze(type, saves, auditScopes);
                },
                SymbolKind.NamedType);
        });
    }

    private static bool IsCommandHandler(INamedTypeSymbol type, INamedTypeSymbol handler) =>
        type.TypeKind == TypeKind.Class && type.AllInterfaces.Any(
            contract => SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, handler));

    private static void Analyze(SymbolStartAnalysisContext context, SaveCalls saves, INamedTypeSymbol auditScopes)
    {
        var written = new ConcurrentBag<(ISymbol Method, IInvocationOperation Operation)>();
        var begun = new ConcurrentBag<(ISymbol Method, IInvocationOperation Operation)>();
        context.RegisterOperationAction(
            operation =>
            {
                var call = (IInvocationOperation)operation.Operation;
                if (saves.IsSave(call) || IsSettingsChange(call))
                    written.Add((operation.ContainingSymbol, call));
                else if (call.TargetMethod.Name == "Begin" && SymbolEqualityComparer.Default.Equals(
                    call.TargetMethod.ContainingType,
                    auditScopes))
                    begun.Add((operation.ContainingSymbol, call));
            },
            OperationKind.Invocation);
        context.RegisterSymbolEndAction(end =>
        {
            foreach (var save in written.Where(save => !IsAudited(save, begun)))
            {
                end.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.CommandNotAudited,
                    SaveCalls.LocationOf(save.Operation),
                    end.Symbol.Name));
            }
        });
    }

    private static bool IsAudited(
        (ISymbol Method, IInvocationOperation Operation) save,
        IReadOnlyCollection<(ISymbol Method, IInvocationOperation Operation)> begun)
    {
        var inMethod = begun.Where(call => SymbolEqualityComparer.Default.Equals(call.Method, save.Method)).ToList();
        return inMethod.Count == 0
            ? begun.Count > 0
            : inMethod.Any(call => call.Operation.Syntax.SpanStart < save.Operation.Syntax.SpanStart);
    }

    private static bool IsSettingsChange(IInvocationOperation call) =>
        call.TargetMethod is { Name: "ChangeAsync", ContainingType.Name: "ISettingsWriter" };
}
