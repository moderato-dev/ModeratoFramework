using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Generators;

internal static class ErrorParser
{
    private const int MaxDepth = 32;

    public static bool IsCandidate(SyntaxNode node, CancellationToken cancellationToken) =>
        node is RecordDeclarationSyntax { BaseList.Types.Count: > 0 } record &&
        !record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword);

    public static ErrorModel? Parse(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var declaration = (RecordDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken) is not { IsAbstract: false } type ||
            DepthBelowDomainError(type) is not { } depth)
        {
            return null;
        }

        var (code, isConstant, location) = ResolveCode(
            type,
            context.SemanticModel.Compilation,
            declaration.Identifier.GetLocation(),
            cancellationToken);
        return new ErrorModel(
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            type.Name,
            code,
            isConstant,
            LocationInfo.From(location),
            new EquatableArray<ParameterModel>(Parameters(type)),
            IsReadable(type),
            depth);
    }

    public static bool IsDomainError(ITypeSymbol type) =>
        type is
        {
            Name: "DomainError",
            ContainingNamespace:
            {
                Name: "Results",
                ContainingNamespace: { Name: "Moderato", ContainingNamespace.IsGlobalNamespace: true }
            }
        };

    private static int? DepthBelowDomainError(INamedTypeSymbol type)
    {
        var depth = 0;
        for (var current = type.BaseType; current is not null && depth < MaxDepth; current = current.BaseType)
        {
            if (IsDomainError(current))
            {
                return depth;
            }

            depth++;
        }

        return null;
    }

    // A code fixed in a base type of another assembly is not this project's to check.
    private static (string? Code, bool IsConstant, Location Location) ResolveCode(
        INamedTypeSymbol type, Compilation compilation, Location fallback, CancellationToken cancellationToken)
    {
        var current = type;
        for (var guard = 0; guard < MaxDepth && current is not null && !IsDomainError(current); guard++)
        {
            if (current.DeclaringSyntaxReferences.IsEmpty)
            {
                return (null, true, fallback);
            }

            var baseCall = FindPrimaryBaseCall(current, cancellationToken);
            if (baseCall is null)
            {
                current = current.BaseType;
                continue;
            }

            var model = compilation.GetSemanticModel(baseCall.SyntaxTree);
            if (model.GetSymbolInfo(baseCall, cancellationToken).Symbol is not IMethodSymbol constructor)
            {
                // Does not compile; the compiler reports it.
                return (null, true, fallback);
            }

            var parameter = constructor.Parameters.FirstOrDefault(
                parameter => string.Equals(parameter.Name, "Code", StringComparison.OrdinalIgnoreCase));
            if (parameter is null)
            {
                current = constructor.ContainingType;
                continue;
            }

            var argument = FindArgument(baseCall.ArgumentList, constructor, parameter);
            if (argument is null)
            {
                return (null, false, baseCall.GetLocation());
            }

            return model.GetConstantValue(
                argument.Expression,
                cancellationToken) is { HasValue: true, Value: string code }
                ? (code, true, argument.Expression.GetLocation())
                : (null, false, argument.Expression.GetLocation());
        }

        return (null, false, fallback);
    }

    private static PrimaryConstructorBaseTypeSyntax? FindPrimaryBaseCall(
        INamedTypeSymbol type,
        CancellationToken cancellationToken) =>
        type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .Select(declaration => declaration.BaseList?.Types.FirstOrDefault() as PrimaryConstructorBaseTypeSyntax)
            .FirstOrDefault(call => call is not null);

    private static ArgumentSyntax? FindArgument(
        ArgumentListSyntax arguments,
        IMethodSymbol constructor,
        IParameterSymbol parameter)
    {
        for (var index = 0; index < arguments.Arguments.Count; index++)
        {
            var argument = arguments.Arguments[index];
            var isMatch = argument.NameColon is { } name
                ? name.Name.Identifier.ValueText == parameter.Name
                : index < constructor.Parameters.Length && SymbolEqualityComparer.Default.Equals(
                    constructor.Parameters[index],
                    parameter);
            if (isMatch)
            {
                return argument;
            }
        }

        return null;
    }

    private static List<ParameterModel> Parameters(INamedTypeSymbol type)
    {
        var names = new HashSet<string>(StringComparer.Ordinal) { "Code", "EqualityContract" };
        var parameters = new List<ParameterModel>();
        for (var current = type; current is not null && !IsDomainError(current); current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol
                    {
                        IsStatic: false,
                        IsIndexer: false,
                        DeclaredAccessibility: Accessibility.Public,
                        GetMethod: not null
                    } property &&
                    names.Add(property.Name))
                {
                    parameters.Add(Parameter(property));
                }
            }
        }

        return parameters;
    }

    private static ParameterModel Parameter(IPropertySymbol property)
    {
        var placeholder = IcuNames.Placeholder(property.Name);
        var isNullable =
            property.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var type = isNullable ? ((INamedTypeSymbol)property.Type).TypeArguments[0] : property.Type;
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
        {
            return new ParameterModel(
                property.Name,
                placeholder,
                null,
                EquatableArray<string>.Empty,
                IsNullableEnum: false,
                FormatOf(type));
        }

        var members = enumType.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue).Select(
            field => field.Name);
        return new ParameterModel(
            property.Name,
            placeholder,
            enumType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            new EquatableArray<string>(members),
            isNullable,
            Format: null);
    }

    private static IcuArgumentType? FormatOf(ITypeSymbol type) => type switch
    {
        {
            SpecialType: SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16
                or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
                or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single
                or SpecialType.System_Double or SpecialType.System_Decimal
        } => IcuArgumentType.Number,
        { SpecialType: SpecialType.System_DateTime } => IcuArgumentType.Date,
        {
            Name: "DateTimeOffset" or "DateOnly",
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
        } => IcuArgumentType.Date,
        {
            Name: "TimeOnly",
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }
        } => IcuArgumentType.Time,
        _ => null,
    };

    private static bool IsReadable(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsGenericType || current.IsFileLocal ||
                current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal
                    or Accessibility.ProtectedOrInternal))
            {
                return false;
            }
        }

        return true;
    }
}
