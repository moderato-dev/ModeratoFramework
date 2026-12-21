using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Api;

/// <summary>
/// MOD0801: the <c>Delegate</c> handler of a <c>Map*</c> call inside an <c>IEndpoint</c> is not an inline lambda.
/// MOD0802: a parameter of that lambda has no binding source attribute and is not a type ASP.NET Core binds by itself.
/// Test projects are exempt (fixtures exercise ASP.NET Core's own inference).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EndpointHandlerAnalyzer : DiagnosticAnalyzer
{
    private const string EndpointInterface = "Moderato.AspNetCore.Endpoints.IEndpoint";

    private static readonly string[] BindingAttributes =
    [
        "Microsoft.AspNetCore.Mvc.FromRouteAttribute",
        "Microsoft.AspNetCore.Mvc.FromQueryAttribute",
        "Microsoft.AspNetCore.Mvc.FromBodyAttribute",
        "Microsoft.AspNetCore.Mvc.FromHeaderAttribute",
        "Microsoft.AspNetCore.Mvc.FromFormAttribute",
        "Microsoft.AspNetCore.Mvc.FromServicesAttribute",
        "Microsoft.AspNetCore.Http.AsParametersAttribute",
        "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute",
    ];

    private static readonly string[] SelfBoundTypes =
    [
        "System.Threading.CancellationToken",
        "Microsoft.AspNetCore.Http.HttpContext",
        "Microsoft.AspNetCore.Http.HttpRequest",
        "Microsoft.AspNetCore.Http.HttpResponse",
        "System.Security.Claims.ClaimsPrincipal",
        "Microsoft.AspNetCore.Http.IFormFile",
        "Microsoft.AspNetCore.Http.IFormFileCollection",
        "Microsoft.AspNetCore.Http.IFormCollection",
        "System.IO.Stream",
        "System.IO.Pipelines.PipeReader",
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.EndpointHandlerNotInline, Descriptors.ImplicitBindingSource);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var endpoint = start.Compilation.GetTypeByMetadataName(EndpointInterface);
            var handlerType = start.Compilation.GetSpecialType(SpecialType.System_Delegate);
            if (endpoint is null || CompilationKinds.IsTestProject(start.Compilation))
                return;

            var attributes = Resolve(start.Compilation, BindingAttributes);
            var selfBound = Resolve(start.Compilation, SelfBoundTypes);
            start.RegisterOperationAction(
                c => Analyze(c, endpoint, handlerType, attributes, selfBound),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context, INamedTypeSymbol endpoint, INamedTypeSymbol handlerType,
        ImmutableArray<INamedTypeSymbol> attributes, ImmutableArray<INamedTypeSymbol> selfBound)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!invocation.TargetMethod.Name.StartsWith("Map", StringComparison.Ordinal) || !IsInEndpoint(
            context.ContainingSymbol,
            endpoint))
            return;

        foreach (var argument in invocation.Arguments)
        {
            if (!SymbolEqualityComparer.Default.Equals(argument.Parameter?.Type, handlerType))
                continue;

            var value = argument.Value;
            while (value is IConversionOperation conversion)
                value = conversion.Operand;

            if (value is IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda })
            {
                foreach (var parameter in lambda.Symbol.Parameters)
                {
                    if (!HasBindingSource(parameter, attributes) && !IsSelfBound(parameter.Type, selfBound))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.ImplicitBindingSource,
                            parameter.Locations.FirstOrDefault() ?? argument.Syntax.GetLocation(),
                            parameter.Name));
                    }
                }
            }
            else
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.EndpointHandlerNotInline,
                    argument.Value.Syntax.GetLocation(),
                    argument.Value.Syntax.ToString(),
                    invocation.TargetMethod.Name));
            }
        }
    }

    private static bool IsInEndpoint(ISymbol? symbol, INamedTypeSymbol endpoint)
    {
        for (var type = symbol?.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.AllInterfaces.Any(item => SymbolEqualityComparer.Default.Equals(item, endpoint)))
                return true;
        }

        return false;
    }

    private static bool HasBindingSource(IParameterSymbol parameter, ImmutableArray<INamedTypeSymbol> attributes) =>
        parameter.GetAttributes().Any(
            attribute => attributes.Any(item => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, item)));

    private static bool IsSelfBound(ITypeSymbol type, ImmutableArray<INamedTypeSymbol> selfBound)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];

        if (selfBound.Any(item => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, item)))
            return true;

        return type.GetMembers("BindAsync").Any(member => member is IMethodSymbol { IsStatic: true });
    }

    private static ImmutableArray<INamedTypeSymbol> Resolve(Compilation compilation, string[] names) =>
        [.. names.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()];
}
