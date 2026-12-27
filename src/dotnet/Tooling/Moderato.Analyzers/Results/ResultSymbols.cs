using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers.Results;

internal sealed class ResultSymbols
{
    private const int MaxUnionDepth = 4;

    private ResultSymbols(Compilation compilation)
    {
        MustUse = compilation.GetTypeByMetadataName(ResultTypeNames.MustUseAttribute);
        ErrorOnlyResult = compilation.GetTypeByMetadataName(ResultTypeNames.ErrorOnlyResult);
        ValueResult = compilation.GetTypeByMetadataName(ResultTypeNames.ValueResult);
        DomainError = compilation.GetTypeByMetadataName(ResultTypeNames.DomainError);
        Failure = compilation.GetTypeByMetadataName(ResultTypeNames.Failure);
        ErrorKinds = [
            .. ResultTypeNames.ErrorKinds.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()
        ];
        ErrorKindMappers = [
            .. ResultTypeNames.ErrorKindMappers.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>()
        ];
        Task = compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1");
        ValueTask = compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask`1");
    }

    public INamedTypeSymbol? MustUse { get; }

    public INamedTypeSymbol? ErrorOnlyResult { get; }

    public INamedTypeSymbol? ValueResult { get; }

    public INamedTypeSymbol? DomainError { get; }

    public INamedTypeSymbol? Failure { get; }

    private INamedTypeSymbol[] ErrorKinds { get; }

    private INamedTypeSymbol[] ErrorKindMappers { get; }

    private INamedTypeSymbol? Task { get; }

    private INamedTypeSymbol? ValueTask { get; }

    public static ResultSymbols Create(Compilation compilation) => new(compilation);

    public bool IsMustUseOrTaskOfMustUse(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol named)
            return false;

        if (IsMustUse(named))
            return true;

        var definition = named.OriginalDefinition;
        return named.TypeArguments.Length == 1
            && (Equal(definition, Task) || Equal(definition, ValueTask))
            && IsMustUse(named.TypeArguments[0]);
    }

    public bool IsMustUse(ITypeSymbol? type)
    {
        if (MustUse is null || type is null)
            return false;

        type = UnwrapNullable(type);
        foreach (var attribute in type.OriginalDefinition.GetAttributes())
        {
            if (Equal(attribute.AttributeClass, MustUse))
                return true;
        }

        return false;
    }

    public bool IsResult(ITypeSymbol? type) =>
        type is not null && (Equal(type.OriginalDefinition, ErrorOnlyResult) || Equal(
            type.OriginalDefinition,
            ValueResult));

    public bool IsValueResult(ITypeSymbol? type) => type is not null && Equal(type.OriginalDefinition, ValueResult);

    public bool IsDomainError(ITypeSymbol? type) => Equal(type, DomainError);

    public bool IsFailure(ITypeSymbol? type) => Equal(type, Failure);

    public bool DerivesFromDomainError(ITypeSymbol? type)
    {
        if (DomainError is null || type is null)
            return false;

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (Equal(current, DomainError))
                return true;
        }

        return false;
    }

    public bool DerivesFromErrorKind(ITypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            foreach (var kind in ErrorKinds)
            {
                if (Equal(current, kind))
                    return true;
            }
        }

        return false;
    }

    public bool IsErrorKindMapper(IMethodSymbol method)
    {
        if (!string.Equals(method.Name, ResultTypeNames.ErrorKindMapperMethod, StringComparison.Ordinal))
            return false;

        foreach (var mapper in ErrorKindMappers)
        {
            if (Equal(method.ContainingType?.OriginalDefinition, mapper))
                return true;
        }

        return false;
    }

    public bool IsErrorUnion(ITypeSymbol? type) => IsErrorUnion(type, 0);

    public bool IsValidErrorType(ITypeSymbol type) =>
        type.TypeKind is TypeKind.TypeParameter or TypeKind.Error || DerivesFromDomainError(type) || IsErrorUnion(type);

    public static ITypeSymbol UnwrapNullable(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            ? nullable.TypeArguments[0]
            : type;

    private bool IsErrorUnion(ITypeSymbol? type, int depth)
    {
        if (type is null || depth > MaxUnionDepth || DomainError is null)
            return false;

        type = UnwrapNullable(type);
        if (!type.IsUnion || type.UnionCaseTypes.IsDefaultOrEmpty)
            return false;

        foreach (var caseType in type.UnionCaseTypes)
        {
            if (!DerivesFromDomainError(caseType) && !IsErrorUnion(caseType, depth + 1))
                return false;
        }

        return true;
    }

    private static bool Equal(ISymbol? left, ISymbol? right) =>
        left is not null && SymbolEqualityComparer.Default.Equals(left, right);
}
