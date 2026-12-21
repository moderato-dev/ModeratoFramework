using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Moderato.Analyzers.Architecture;

namespace Moderato.Analyzers.Contracts;

/// <summary>
/// MOD0701: a contract (a type in a module's <c>Application.Contracts</c>, or an integration event anywhere) has a
/// non-nullable value-object property that is neither a constructor parameter nor <c>required</c>. System.Text.Json
/// never calls a converter for an absent member, so the value would stay an unvalidated <c>default</c> (ADR-0042).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RequiredValueObjectMemberAnalyzer : DiagnosticAnalyzer
{
    private const string ValueObjectInterface = "Moderato.StronglyTypedValues.IValueObject`2";
    private const string IntegrationEventInterface = "Moderato.Contracts.IIntegrationEvent";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.RequiredValueObjectMember);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var valueObject = start.Compilation.GetTypeByMetadataName(ValueObjectInterface);
            if (valueObject is null)
                return;

            var integrationEvent = start.Compilation.GetTypeByMetadataName(IntegrationEventInterface);
            var isContractsAssembly = ModuleAssembly.TryParse(
                start.Compilation.AssemblyName)?.Layer == ModuleLayer.ApplicationContracts;
            start.RegisterSymbolAction(
                symbol => Analyze(symbol, valueObject, integrationEvent, isContractsAssembly),
                SymbolKind.NamedType);
        });
    }

    private static void Analyze(
        SymbolAnalysisContext context,
        INamedTypeSymbol valueObject,
        INamedTypeSymbol? integrationEvent,
        bool isContractsAssembly)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || Implements(type, valueObject))
            return;

        var isContract = isContractsAssembly
            || (integrationEvent is not null && type.AllInterfaces.Any(
                item => SymbolEqualityComparer.Default.Equals(item, integrationEvent)));
        if (!isContract)
            return;

        var parameters = new HashSet<string>(
            type.InstanceConstructors.Where(constructor => constructor.DeclaredAccessibility == Accessibility.Public)
                .SelectMany(constructor => constructor.Parameters)
                .Select(parameter => parameter.Name),
            StringComparer.OrdinalIgnoreCase);

        foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (property.IsStatic || property.IsRequired || property.IsImplicitlyDeclared
                || property.DeclaredAccessibility != Accessibility.Public
                || property.Type is not INamedTypeSymbol { TypeKind: TypeKind.Struct } propertyType
                || !Implements(propertyType, valueObject)
                || parameters.Contains(property.Name))
            {
                continue;
            }

            var location = property.Locations.FirstOrDefault();
            if (location is not null && location.IsInSource)
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        Descriptors.RequiredValueObjectMember,
                        location,
                        property.Name,
                        type.Name,
                        propertyType.Name));
        }
    }

    private static bool Implements(INamedTypeSymbol type, INamedTypeSymbol valueObject) =>
        type.AllInterfaces.Any(item => SymbolEqualityComparer.Default.Equals(item.OriginalDefinition, valueObject));
}
