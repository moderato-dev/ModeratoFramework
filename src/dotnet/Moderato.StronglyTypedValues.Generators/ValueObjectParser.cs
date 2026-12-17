using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>Turns one <c>[ValueObject&lt;TValue&gt;]</c> type into a <see cref="ValueObjectCandidate"/>.</summary>
internal static class ValueObjectParser
{
    /// <summary>Members the generator writes unless the author did (by name).</summary>
    private static readonly string[] GeneratedMembers =
        ["IsDefault", "Create", "TryCreate", "From", "Parse", "TryParse", "ToString", "Equals", "GetHashCode"];

    public static ValueObjectCandidate Parse(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var declaration = (TypeDeclarationSyntax)context.TargetNode;
        var location = LocationInfo.From(declaration.Identifier.GetLocation());
        var diagnostics = new List<DiagnosticInfo>();

        void Report(DiagnosticDescriptor descriptor, params string[] arguments) =>
            diagnostics.Add(new DiagnosticInfo(descriptor, location, new EquatableArray<string>([type.Name, .. arguments])));

        if (type.ContainingType is not null || type.IsGenericType || type.IsFileLocal)
        {
            Report(ValueObjectDiagnostics.NotTopLevel);
        }

        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            Report(ValueObjectDiagnostics.NotPartial);
        }

        if (type is not { IsRecord: true, IsReadOnly: true, TypeKind: TypeKind.Struct })
        {
            Report(ValueObjectDiagnostics.NotReadonlyRecordStruct);
        }
        else if (declaration.ParameterList is not null || HasOwnConstructor(type) || HasInstanceState(type))
        {
            Report(ValueObjectDiagnostics.NotGeneratorOwned);
        }

        var valueType = context.Attributes[0].AttributeClass?.TypeArguments.FirstOrDefault();
        var kind = valueType is null ? null : KindOf(valueType);
        if (kind is null)
        {
            Report(ValueObjectDiagnostics.UnsupportedValueType, valueType?.ToDisplayString() ?? "?");
        }

        ITypeSymbol? error = null;
        if (valueType is not null)
        {
            error = FindValidate(type, valueType);
            if (error is null)
            {
                Report(ValueObjectDiagnostics.MissingValidate, valueType.ToDisplayString());
            }
            else if (!DerivesFrom(error, "Moderato.Results.InvalidError"))
            {
                Report(ValueObjectDiagnostics.NotInvalidError, error.ToDisplayString());
            }
        }

        var all = new EquatableArray<DiagnosticInfo>(diagnostics);
        if (kind is null || error is null || diagnostics.Any(diagnostic => diagnostic.Descriptor.DefaultSeverity == DiagnosticSeverity.Error))
        {
            return new ValueObjectCandidate(null, all);
        }

        var model = new ValueObjectModel(
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            type.Name,
            type.DeclaredAccessibility == Accessibility.Public ? "public" : "internal",
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            kind.Value,
            error.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            HasNormalize: type.GetMembers("Normalize").OfType<IMethodSymbol>().Any(method => IsHook(method, valueType!) && SymbolEqualityComparer.Default.Equals(method.ReturnType, valueType)),
            new EquatableArray<string>(GeneratedMembers.Where(name => type.GetMembers(name).Any(member => !member.IsImplicitlyDeclared))),
            GeneratesJsonConverter: !type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonConverterAttribute"));
        return new ValueObjectCandidate(model, all);
    }

    /// <summary>The error type of <c>static TError? Validate(TValue value)</c> when TError derives from <c>DomainError</c>.</summary>
    private static ITypeSymbol? FindValidate(INamedTypeSymbol type, ITypeSymbol valueType) =>
        type.GetMembers("Validate").OfType<IMethodSymbol>()
            .Where(method => IsHook(method, valueType) && method.ReturnType.IsReferenceType && DerivesFrom(method.ReturnType, "Moderato.Results.DomainError"))
            .Select(method => method.ReturnType)
            .FirstOrDefault();

    private static bool IsHook(IMethodSymbol method, ITypeSymbol valueType) =>
        method is { IsStatic: true, Parameters.Length: 1 } && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), valueType.WithNullableAnnotation(NullableAnnotation.NotAnnotated));

    private static bool DerivesFrom(ITypeSymbol type, string baseName)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == baseName)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasOwnConstructor(INamedTypeSymbol type) =>
        type.InstanceConstructors.Any(constructor => !constructor.IsImplicitlyDeclared);

    private static bool HasInstanceState(INamedTypeSymbol type) =>
        type.GetMembers().Any(member => member is IFieldSymbol or IPropertySymbol && member is { IsStatic: false, IsImplicitlyDeclared: false });

    private static IdValueKind? KindOf(ITypeSymbol type) => type switch
    {
        { SpecialType: SpecialType.System_Int32 } => IdValueKind.Int32,
        { SpecialType: SpecialType.System_Int64 } => IdValueKind.Int64,
        { SpecialType: SpecialType.System_Decimal } => IdValueKind.Decimal,
        { SpecialType: SpecialType.System_String } => IdValueKind.String,
        { Name: "Guid", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } => IdValueKind.Guid,
        { Name: "DateOnly", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } } => IdValueKind.DateOnly,
        _ => null,
    };
}
