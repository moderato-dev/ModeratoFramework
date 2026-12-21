using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.StronglyTypedValues.Generators;

/// <summary>Turns one <c>[StronglyTypedId]</c> type into an <see cref="IdCandidate"/>.</summary>
internal static class IdParser
{
    private const string ValueName = "Value";
    private const string NewName = "New";

    public static IdCandidate Parse(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var declaration = (TypeDeclarationSyntax)context.TargetNode;
        var location = LocationInfo.From(declaration.Identifier.GetLocation());
        var diagnostics = new List<DiagnosticInfo>();

        void Report(DiagnosticDescriptor descriptor, params string[] arguments) =>
            diagnostics.Add(
                new DiagnosticInfo(descriptor, location, new EquatableArray<string>([type.Name, .. arguments])));

        if (type.ContainingType is not null || type.IsGenericType || type.IsFileLocal)
        {
            Report(IdDiagnostics.NotTopLevel);
        }

        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            Report(IdDiagnostics.NotPartial);
        }

        IdValueKind? kind = null;
        if (type is not { IsRecord: true, IsReadOnly: true, TypeKind: TypeKind.Struct })
        {
            Report(IdDiagnostics.NotReadonlyRecordStruct);
        }
        else if (FindValueParameter(type, cancellationToken) is not { } value || HasOtherInstanceState(type))
        {
            Report(IdDiagnostics.NotSingleValue);
        }
        else
        {
            kind = KindOf(value.Type);
            if (kind is null)
            {
                Report(IdDiagnostics.UnsupportedValueType, value.Type.ToDisplayString());
            }
        }

        var guidKind = GuidKindOf(context.Attributes[0]);
        var owner = OwnerOf(context.Attributes[0]);
        if (HasEmptyOwner(context.Attributes[0]))
        {
            Report(IdDiagnostics.EmptyOwner);
        }
        else if (owner is not null && guidKind is not null)
        {
            Report(IdDiagnostics.GuidKindWithOwner);
        }
        else if (owner is null && kind == IdValueKind.Guid && (guidKind is null or IdGuidKind.None))
        {
            Report(IdDiagnostics.MissingGuidKind);
        }
        else if (kind is not null && kind != IdValueKind.Guid && guidKind is not null)
        {
            Report(IdDiagnostics.GuidKindWithoutGuid);
        }

        if (diagnostics.Count > 0 || kind is null)
        {
            return new IdCandidate(null, new EquatableArray<DiagnosticInfo>(diagnostics));
        }

        var model = new IdModel(
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            type.Name,
            type.DeclaredAccessibility == Accessibility.Public ? "public" : "internal",
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            kind.Value,
            guidKind ?? IdGuidKind.None,
            owner,
            GeneratesNew: kind == IdValueKind.Guid && owner is null && !HasAuthorNew(type, guidKind ?? IdGuidKind.None),
            GeneratesJsonConverter: !HasAuthorJsonConverter(type));
        return new IdCandidate(model, EquatableArray<DiagnosticInfo>.Empty);
    }

    /// <summary>
    /// Whether the author wrote a <c>static New</c> with the parameters the generator would emit for
    /// <paramref name="guidKind"/> (none for V4, one <c>System.TimeProvider</c> otherwise). Another overload does not
    /// count: the generated one is added.
    /// </summary>
    private static bool HasAuthorNew(INamedTypeSymbol type, IdGuidKind guidKind) =>
        type.GetMembers(NewName).OfType<IMethodSymbol>().Any(method =>
            method.IsStatic && (guidKind == IdGuidKind.V4
                ? method.Parameters.Length == 0
                : method.Parameters is { Length: 1 } parameters && parameters[0].Type is
                {
                    Name: "TimeProvider",
                    ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
                }));

    /// <summary>
    /// Whether the author put a <c>System.Text.Json.Serialization.JsonConverterAttribute</c> on the type.
    /// </summary>
    private static bool HasAuthorJsonConverter(INamedTypeSymbol type) =>
        type.GetAttributes().Any(
            attribute =>
                attribute.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonConverterAttribute");

    /// <summary>The single parameter of the primary (positional) constructor, when it is named <c>Value</c>.</summary>
    private static IParameterSymbol? FindValueParameter(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var primary = type.InstanceConstructors.FirstOrDefault(constructor =>
            constructor.Parameters.Length > 0 &&
            constructor.DeclaringSyntaxReferences.Any(
                reference => reference.GetSyntax(cancellationToken) is TypeDeclarationSyntax));
        return primary is { Parameters.Length: 1 } && primary.Parameters[0].Name == ValueName
            ? primary.Parameters[0]
            : null;
    }

    private static bool HasOtherInstanceState(INamedTypeSymbol type) =>
        type.GetMembers().Any(member => member switch
        {
            { IsStatic: true } or { IsImplicitlyDeclared: true } => false,
            IPropertySymbol property => property.Name != ValueName,
            IFieldSymbol field => field.AssociatedSymbol is null,
            _ => false,
        });

    /// <summary>
    /// The <c>GuidKind</c> constructor argument: <see langword="null"/> when absent, <see cref="IdGuidKind.None"/> when
    /// the value is not a defined kind.
    /// </summary>
    private static IdGuidKind? GuidKindOf(AttributeData attribute) =>
        attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int value
            ? value is >= (int)IdGuidKind.V4 and <= (int)IdGuidKind.SqlServerSequential
                ? (IdGuidKind)value
                : IdGuidKind.None
            : null;

    /// <summary>
    /// The <c>Owner</c> named argument; <see langword="null"/> when absent or blank (blank: MODID009).
    /// </summary>
    private static string? OwnerOf(AttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(
            argument => argument.Key == "Owner").Value.Value is string owner && owner.Trim().Length > 0 ? owner : null;

    private static bool HasEmptyOwner(AttributeData attribute) =>
        attribute.NamedArguments.Any(
            argument => argument.Key == "Owner"
                && (argument.Value.Value is not string owner || owner.Trim().Length == 0));

    private static IdValueKind? KindOf(ITypeSymbol type) => type switch
    {
        { SpecialType: SpecialType.System_Int32 } => IdValueKind.Int32,
        { SpecialType: SpecialType.System_Int64 } => IdValueKind.Int64,
        {
            SpecialType: SpecialType.System_String,
            NullableAnnotation: not NullableAnnotation.Annotated
        } => IdValueKind.String,
        {
            Name: "Guid",
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
        } => IdValueKind.Guid,
        _ => null,
    };
}
