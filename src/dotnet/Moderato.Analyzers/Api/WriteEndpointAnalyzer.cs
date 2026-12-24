using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Api;

/// <summary>
/// MOD0803: a <c>MapPost</c>/<c>MapPut</c>/<c>MapPatch</c>/<c>MapDelete</c> inside an <c>IEndpoint</c> has no
/// <c>.Audited(...)</c>. MOD0804: a <c>MapPost</c> that answers 201 Created has no <c>.RequireIdempotencyKey()</c>.
/// Each rule runs only where its package is referenced; test projects are exempt.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WriteEndpointAnalyzer : DiagnosticAnalyzer
{
    private const string AuditedPackage = "Moderato.AspNetCore.Auditing.AuditedMetadata";
    private const string IdempotencyPackage = "Moderato.AspNetCore.Idempotency.IdempotencyKeyMetadata";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.WriteEndpointNotAudited, Descriptors.CreateWithoutIdempotencyKey);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var endpoint = start.Compilation.GetTypeByMetadataName(EndpointTypes.Endpoint);
            if (endpoint is null || CompilationKinds.IsTestProject(start.Compilation))
                return;

            var isAuditingUsed = start.Compilation.GetTypeByMetadataName(AuditedPackage) is not null;
            var isIdempotencyUsed = start.Compilation.GetTypeByMetadataName(IdempotencyPackage) is not null;
            start.RegisterOperationAction(
                c => Analyze(c, endpoint, isAuditingUsed, isIdempotencyUsed),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context, INamedTypeSymbol endpoint, bool isAuditingUsed, bool isIdempotencyUsed)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var map = invocation.TargetMethod.Name;
        if (map is not ("MapPost" or "MapPut" or "MapPatch" or "MapDelete")
            || invocation.Syntax is not InvocationExpressionSyntax syntax
            || !EndpointTypes.IsInEndpoint(context.ContainingSymbol, endpoint))
            return;

        var chain = ChainOf(syntax);
        var configuration = ConfigurationOf(syntax, chain);
        if (isAuditingUsed && !configuration.Any(name => name is "Audited" or "AuditedRead"))
            Report(context, Descriptors.WriteEndpointNotAudited, syntax, map);

        if (isIdempotencyUsed && map == "MapPost" && IsCreate(chain)
            && !configuration.Contains("RequireIdempotencyKey"))
            Report(context, Descriptors.CreateWithoutIdempotencyKey, syntax, map);
    }

    private static void Report(
        OperationAnalysisContext context, DiagnosticDescriptor rule, InvocationExpressionSyntax syntax, string map) =>
        context.ReportDiagnostic(Diagnostic.Create(
            rule,
            syntax.Expression is MemberAccessExpressionSyntax access
                ? access.Name.GetLocation()
                : syntax.GetLocation(),
            context.ContainingSymbol.ContainingType.Name,
            map));

    // The whole fluent expression: app.MapPost(...).WithName(...).Audited(...).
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

        // var endpoint = app.MapPost(...); endpoint.Audited(...);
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
