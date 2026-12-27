using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.DataAccess;

/// <summary>MOD0405: a method of a use-case handler (a class named <c>*Handler</c> or an
/// <c>IIntegrationEventHandler&lt;T&gt;</c>) reaches a save after another save, also through a loop (ADR-0021). A save:
/// <c>SaveChanges</c>, <c>SaveAggregateAsync</c>, <c>SaveVersionedAsync</c>, or an async write method of a
/// <c>*Repository</c>.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleSaveAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.SavesMoreThanOnce);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (CompilationKinds.IsTestProject(start.Compilation))
                return;

            var types = new KnownTypes(start.Compilation);
            start.RegisterOperationBlockAction(block => Analyze(block, types));
        });
    }

    private static void Analyze(OperationBlockAnalysisContext context, KnownTypes types)
    {
        if (context.OwningSymbol is not IMethodSymbol { ContainingType: { } type } || !types.IsUseCaseHandler(type))
            return;

        foreach (var body in context.OperationBlocks)
        {
            if (body.DescendantsAndSelf().OfType<IInvocationOperation>().Any(types.IsSave))
                Report(context, context.GetControlFlowGraph(body), types);
        }
    }

    private static void Report(OperationBlockAnalysisContext context, ControlFlowGraph graph, KnownTypes types)
    {
        var saves = graph.Blocks.ToDictionary(block => block.Ordinal, block => SavesIn(block, types));
        var afterASave = new HashSet<int>();
        foreach (var block in graph.Blocks.Where(block => saves[block.Ordinal].Count > 0))
            AddReachable(block, afterASave);

        var again = saves.SelectMany(block => afterASave.Contains(block.Key) ? block.Value : block.Value.Skip(1));
        foreach (var save in again)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.SavesMoreThanOnce,
                SaveCalls.LocationOf(save),
                context.OwningSymbol.ContainingType.Name));
        }
    }

    private static List<IInvocationOperation> SavesIn(BasicBlock block, KnownTypes types) =>
        block.Operations.Concat(block.BranchValue is { } branch ? [branch] : Array.Empty<IOperation>())
            .SelectMany(operation => operation.DescendantsAndSelf())
            .OfType<IInvocationOperation>()
            .Where(types.IsSave)
            .ToList();

    private static void AddReachable(BasicBlock from, HashSet<int> reached)
    {
        var pending = new Stack<BasicBlock>([from]);
        while (pending.Count > 0)
        {
            var block = pending.Pop();
            foreach (var next in new[] { block.FallThroughSuccessor, block.ConditionalSuccessor })
            {
                if (next?.Destination is { } destination && reached.Add(destination.Ordinal))
                    pending.Push(destination);
            }
        }
    }

    private sealed class KnownTypes(
        Compilation compilation
    )
    {
        private readonly SaveCalls _saves = new(compilation);

        private readonly INamedTypeSymbol? _messageHandler = compilation.GetTypeByMetadataName(
            "Moderato.Messaging.Abstractions.IIntegrationEventHandler`1");

        public bool IsSave(IInvocationOperation call) => _saves.IsSave(call);

        public bool IsUseCaseHandler(INamedTypeSymbol type) =>
            type.TypeKind == TypeKind.Class
            && (type.Name.EndsWith("Handler", StringComparison.Ordinal)
                || (_messageHandler is not null && type.AllInterfaces.Any(
                    contract => SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, _messageHandler))));
    }
}
