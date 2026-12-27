using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Api;

/// <summary>
/// MOD0804: a <c>MapPost</c> inside an <c>IEndpoint</c> that answers 201 Created has no
/// <c>.RequireIdempotencyKey()</c>. It runs only where its package is referenced; test projects are exempt.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WriteEndpointAnalyzer : DiagnosticAnalyzer
{
    private const string IdempotencyPackage = "Moderato.Idempotency.AspNetCore.IdempotencyKeyMetadata";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.CreateWithoutIdempotencyKey);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var endpoint = start.Compilation.GetTypeByMetadataName(EndpointTypes.Endpoint);
            if (endpoint is null || CompilationKinds.IsTestProject(start.Compilation)
                || start.Compilation.GetTypeByMetadataName(IdempotencyPackage) is null)
                return;

            start.RegisterOperationAction(c => Analyze(c, endpoint), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol endpoint)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (invocation.TargetMethod.Name != "MapPost"
            || invocation.Syntax is not InvocationExpressionSyntax syntax
            || !EndpointTypes.IsInEndpoint(context.ContainingSymbol, endpoint))
            return;

        var chain = ChainOf(syntax);
        if (IsCreate(chain) && !ConfigurationOf(syntax, chain).Contains("RequireIdempotencyKey"))
            Report(context, syntax);
    }

    private static void Report(OperationAnalysisContext context, InvocationExpressionSyntax syntax) =>
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.CreateWithoutIdempotencyKey,
            syntax.Expression is MemberAccessExpressionSyntax access
                ? access.Name.GetLocation()
                : syntax.GetLocation(),
            context.ContainingSymbol.ContainingType.Name));

    // The whole fluent expression: app.MapPost(...).WithName(...).RequireIdempotencyKey().
    private static ExpressionSyntax ChainOf(InvocationExpressionSyntax map)
    {
        ExpressionSyntax chain = map;
        while (chain.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax outer } access
            && access.Expression == chain)
            chain = outer;

        return chain;
    }

    private static HashSet<string> ConfigurationOf(InvocationExpressionSyntax map, ExpressionSyntax chain)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var call = chain; call != map && call is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax access
        }; call = access.Expression)
            names.Add(access.Name.Identifier.ValueText);

        // var endpoint = app.MapPost(...); endpoint.RequireIdempotencyKey();
        if (chain.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable }
            && variable.FirstAncestorOrSelf<BlockSyntax>() is { } block)
            names.UnionWith(block.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                .Where(access => IsCallOn(access, variable.Identifier.ValueText))
                .Select(access => access.Name.Identifier.ValueText));

        return names;
    }

    private static bool IsCallOn(MemberAccessExpressionSyntax access, string variable)
    {
        var receiver = access.Expression;
        while (receiver is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax inner })
            receiver = inner.Expression;

        return receiver is IdentifierNameSyntax name && name.Identifier.ValueText == variable;
    }

    private static bool IsCreate(ExpressionSyntax chain) =>
        chain.DescendantNodesAndSelf().Any(node => node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } =>
                access.Name.Identifier.ValueText is "ToCreated" or "Created" or "CreatedAtRoute",
            IdentifierNameSyntax name => name.Identifier.ValueText == "Status201Created",
            _ => false,
        });
}
