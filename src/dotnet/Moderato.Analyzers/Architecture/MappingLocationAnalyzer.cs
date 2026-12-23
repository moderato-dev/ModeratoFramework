using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.Architecture;

/// <summary>
/// MOD0506: a contract of the module (a type of its <c>Application.Contracts</c>, integration events and their parts excluded) mapped
/// outside a static <c>*Mappings</c> class of the application: an extension method that returns it, a creation that sets
/// more than two values (an ID and one more are fine), or a read store's projection that only copies members of an
/// aggregate.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MappingLocationAnalyzer : DiagnosticAnalyzer
{
    private const int MaximumValues = 2;
    private const string MappingsSuffix = "Mappings";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.MappingLocation);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            if (ModuleAssembly.TryParse(start.Compilation.AssemblyName) is not { } module)
                return;

            var contracts = new ModuleContracts(
                module,
                start.Compilation.GetTypeByMetadataName("Moderato.Contracts.IIntegrationEvent"));
            if (module.Layer is ModuleLayer.Application or ModuleLayer.Api)
            {
                start.RegisterSymbolAction(symbol => AnalyzeMethod(symbol, contracts), SymbolKind.Method);
                start.RegisterOperationAction(
                    operation => AnalyzeCreation(operation, contracts),
                    OperationKind.ObjectCreation);
            }
            else if (module.Layer == ModuleLayer.Infrastructure)
            {
                start.RegisterOperationAction(
                    operation => AnalyzeProjection(operation, contracts),
                    OperationKind.ObjectCreation);
            }
        });
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context, ModuleContracts contracts)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!method.IsExtensionMethod || contracts.IsMappings(method.ContainingType))
            return;

        if (contracts.Find(method.ReturnType) is { } contract)
            context.ReportDiagnostic(
                Diagnostic.Create(Descriptors.MappingLocation, method.Locations[0], contract.Name));
    }

    private static void AnalyzeCreation(OperationAnalysisContext context, ModuleContracts contracts)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (!IsMapping(creation, contracts) || contracts.IsMappings(context.ContainingSymbol.ContainingType))
            return;

        for (var parent = creation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IObjectCreationOperation outer
                && (IsMapping(outer, contracts) || contracts.IsIntegrationEvent(outer.Type)))
                return;
        }

        Report(context, creation);
    }

    private static bool IsMapping(IObjectCreationOperation creation, ModuleContracts contracts) =>
        contracts.Contains(creation.Type)
        && creation.Arguments.Count(argument => argument.ArgumentKind != ArgumentKind.DefaultValue)
            + (creation.Initializer?.Initializers.Length ?? 0) > MaximumValues;

    private static void AnalyzeProjection(OperationAnalysisContext context, ModuleContracts contracts)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (!contracts.Contains(creation.Type))
            return;

        IOperation projected = creation;
        while (projected.Parent is IConversionOperation or IReturnOperation or IBlockOperation)
            projected = projected.Parent;

        if (projected.Parent is not IAnonymousFunctionOperation { Symbol.Parameters: { Length: 1 } rows })
            return;

        var row = rows[0];
        if (row.Type.ContainingAssembly?.Name != contracts.DomainAssembly
            || !creation.Descendants().All(operation => IsCopy(operation, row)))
            return;

        Report(context, creation);
    }

    private static bool IsCopy(IOperation operation, IParameterSymbol row) => operation switch
    {
        IParameterReferenceOperation reference => SymbolEqualityComparer.Default.Equals(reference.Parameter, row),
        IPropertyReferenceOperation { Property.Name: "Count" or "Length" } => false,
        IPropertyReferenceOperation or IFieldReferenceOperation or IInstanceReferenceOperation => true,
        IObjectCreationOperation or IObjectOrCollectionInitializerOperation => true,
        ISimpleAssignmentOperation or IArgumentOperation or IConversionOperation => true,
        _ => false,
    };

    private static void Report(OperationAnalysisContext context, IObjectCreationOperation creation) =>
        context.ReportDiagnostic(
            Diagnostic.Create(Descriptors.MappingLocation, creation.Syntax.GetLocation(), creation.Type!.Name));

    private sealed class ModuleContracts(
        ModuleAssembly module,
        INamedTypeSymbol? integrationEvent
    )
    {
        private readonly string _assembly = module.Module + ".Application.Contracts";

        public string DomainAssembly { get; } = module.Module + ".Domain";

        public bool Contains(ITypeSymbol? type) =>
            type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct }
            && type.ContainingAssembly?.Name == _assembly
            && !IsIntegrationEvent(type);

        public bool IsIntegrationEvent(ITypeSymbol? type) =>
            type?.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, integrationEvent)) == true;

        public ITypeSymbol? Find(ITypeSymbol type) => type switch
        {
            _ when Contains(type) => type,
            IArrayTypeSymbol array => Find(array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Select(Find).FirstOrDefault(found => found is not null),
            _ => null,
        };

        public bool IsMappings(INamedTypeSymbol? type) =>
            module.Layer == ModuleLayer.Application
            && type is { IsStatic: true }
            && type.Name.EndsWith(MappingsSuffix, StringComparison.Ordinal);
    }
}
