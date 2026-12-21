using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Moderato.Analyzers.Architecture;

namespace Moderato.Analyzers.DataAccess;

/// <summary>
/// MOD0403: a call on <c>System.Text.Json.JsonSerializer</c> in a module's infrastructure project that uses EF Core
/// (<c>Microsoft.EntityFrameworkCore.DbContext</c> resolves): a child list kept as a hand-serialized JSON string
/// (ADR-0050). Infrastructure projects without EF Core (an HTTP client, a payment provider) are not checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandSerializedJsonAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.HandSerializedJson);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (ModuleAssembly.TryParse(start.Compilation.AssemblyName)?.Layer != ModuleLayer.Infrastructure
                || start.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbContext") is null
                || start.Compilation.GetTypeByMetadataName("System.Text.Json.JsonSerializer") is not { } serializer)
            {
                return;
            }

            start.RegisterOperationAction(operation => Analyze(operation, serializer), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol serializer)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!SymbolEqualityComparer.Default.Equals(method.ContainingType, serializer))
            return;

        var location = invocation.Syntax
            is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
            ? access.Name.Identifier.GetLocation()
            : invocation.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.HandSerializedJson, location, method.Name));
    }
}
