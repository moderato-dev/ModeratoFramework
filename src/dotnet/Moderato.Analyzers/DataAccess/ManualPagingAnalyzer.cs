using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.DataAccess;

/// <summary>
/// MOD0402: <c>Queryable.Skip</c> in a member that returns <c>Moderato.Contracts.PagedResult&lt;T&gt;</c> (also inside
/// <c>Task&lt;…&gt;</c>/<c>ValueTask&lt;…&gt;</c>): count, skip, take and project by hand instead of
/// <c>ToPagedResultAsync</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ManualPagingAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.ManualPaging);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var pagedResult = start.Compilation.GetTypeByMetadataName("Moderato.Contracts.PagedResult`1");
            var queryable = start.Compilation.GetTypeByMetadataName("System.Linq.Queryable");
            if (pagedResult is null || queryable is null)
                return;

            start.RegisterOperationAction(
                operation => Analyze(operation, pagedResult, queryable),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context,
        INamedTypeSymbol pagedResult,
        INamedTypeSymbol queryable)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.Name != "Skip" || !SymbolEqualityComparer.Default.Equals(method.ContainingType, queryable))
            return;

        if (context.ContainingSymbol is not IMethodSymbol member || !ReturnsPage(member.ReturnType, pagedResult))
            return;

        var location = invocation.Syntax is Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax
        {
            Expression: Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax access,
        }
            ? access.Name.GetLocation()
            : invocation.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.ManualPaging, location, member.Name));
    }

    private static bool ReturnsPage(ITypeSymbol type, INamedTypeSymbol pagedResult)
    {
        if (type is not INamedTypeSymbol named)
            return false;

        if (SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, pagedResult))
            return true;

        return named.IsGenericType
            && named.Name is "Task" or "ValueTask"
            && named.ContainingNamespace.ToDisplayString() == "System.Threading.Tasks"
            && named.TypeArguments.Length == 1
            && ReturnsPage(named.TypeArguments[0], pagedResult);
    }
}
