using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Naming;

/// <summary>
/// MOD0201: boolean (<c>bool</c>, <c>bool?</c>) properties, fields and parameters start with Is, Has, Can, Was or Had
/// (<c>IsBlocked</c>, <c>isBlocked</c>, <c>_isBlocked</c>). Skipped: names the declaration does not choose (overrides,
/// interface implementations, <c>disposing</c>, extension receivers, extern methods) and record positional properties
/// (their parameter is checked). Locals and lambda parameters are not checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BooleanNameAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] Prefixes = ["Is", "Has", "Can", "Was", "Had"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.BooleanName);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(AnalyzeProperty, SymbolKind.Property);
        context.RegisterSymbolAction(AnalyzeField, SymbolKind.Field);
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
    }

    internal static bool HasBooleanPrefix(string name)
    {
        var trimmed = name.TrimStart('_');
        foreach (var prefix in Prefixes)
        {
            if (trimmed.Length > prefix.Length
                && trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && (char.IsUpper(trimmed[prefix.Length]) || char.IsDigit(trimmed[prefix.Length])))
            {
                return true;
            }
        }

        return false;
    }

    private static void AnalyzeProperty(SymbolAnalysisContext context)
    {
        var property = (IPropertySymbol)context.Symbol;
        if (property.IsIndexer || property.IsImplicitlyDeclared || !IsChosenName(property) || IsRecordPositional(
            property,
            context.CancellationToken))
            return;

        Check(context, property.Type, property.Name, "property", property.Locations);
    }

    private static void AnalyzeField(SymbolAnalysisContext context)
    {
        var field = (IFieldSymbol)context.Symbol;
        if (field.IsImplicitlyDeclared)
            return;

        Check(context, field.Type, field.Name, "field", field.Locations);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (method.MethodKind is not (MethodKind.Ordinary or MethodKind.Constructor)
            || method.IsImplicitlyDeclared
            || method.IsExtern
            || method.PartialDefinitionPart is not null
            || !IsChosenName(method))
        {
            return;
        }

        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsImplicitlyDeclared || (method.IsExtensionMethod && parameter.Ordinal == 0)
                || parameter.Name == "disposing")
                continue;

            Check(context, parameter.Type, parameter.Name, "parameter", parameter.Locations);
        }
    }

    private static void Check(
        SymbolAnalysisContext context,
        ITypeSymbol type,
        string name,
        string kind,
        ImmutableArray<Location> locations)
    {
        if (!IsBoolean(type) || HasBooleanPrefix(name) || locations.IsDefaultOrEmpty || !locations[0].IsInSource)
            return;

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.BooleanName, locations[0], kind, name));
    }

    private static bool IsBoolean(ITypeSymbol type) =>
        type.SpecialType == SpecialType.System_Boolean
        || (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            && nullable.TypeArguments[0].SpecialType == SpecialType.System_Boolean);

    /// <summary>False for overrides and interface implementations: the base declaration chose the name.</summary>
    private static bool IsChosenName(ISymbol member)
    {
        if (member.IsOverride)
            return false;

        switch (member)
        {
            case IPropertySymbol { ExplicitInterfaceImplementations.IsEmpty: false }:
            case IMethodSymbol { ExplicitInterfaceImplementations.IsEmpty: false }:
                return false;
        }

        var type = member.ContainingType;
        if (type is null)
            return true;

        foreach (var contract in type.AllInterfaces)
        {
            foreach (var candidate in contract.GetMembers(member.Name))
            {
                if (SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(candidate), member))
                    return false;
            }
        }

        return true;
    }

    private static bool IsRecordPositional(IPropertySymbol property, CancellationToken cancellationToken)
    {
        if (!property.ContainingType.IsRecord)
            return false;

        foreach (var reference in property.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is ParameterSyntax)
                return true;
        }

        return false;
    }
}
