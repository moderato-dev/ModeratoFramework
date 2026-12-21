using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers.Results;

/// <summary>
/// The Moderato.Results symbols of one compilation; members are null when the package is not referenced.
/// </summary>
internal sealed class ResultSymbols
{
    private const int MaxUnionDepth = 4;

    private ResultSymbols(Compilation compilation)
    {
        MustUse = compilation.GetTypeByMetadataName(ResultTypeNames.MustUseAttribute);
        ErrorOnlyResult = compilation.GetTypeByMetadataName(ResultTypeNames.ErrorOnlyResult);
        ValueResult = compilation.GetTypeByMetadataName(ResultTypeNames.ValueResult);
        DomainError = compilation.GetTypeByMetadataName(ResultTypeNames.DomainError);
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

    private INamedTypeSymbol[] ErrorKinds { get; }

    private INamedTypeSymbol[] ErrorKindMappers { get; }

    private INamedTypeSymbol? Task { get; }

    private INamedTypeSymbol? ValueTask { get; }

    public static ResultSymbols Create(Compilation compilation) => new(compilation);

    /// <summary>
    /// The type, its nullable form, or a <c>Task</c>/<c>ValueTask</c> of it carries <c>[MustUse]</c>.
    /// </summary>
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

    /// <summary>Derives from <c>DomainError</c>; <c>DomainError</c> itself does not count.</summary>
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

    /// <summary>
    /// Derives (directly or not) from one of the error kinds <c>NotFoundError</c>, <c>InvalidReferenceError</c>, ….
    /// </summary>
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

    /// <summary><c>IProblemFactory.From</c> or <c>MessageOutcome.From</c>: maps any error by its kind.</summary>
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

    /// <summary>A <c>union</c> whose cases all derive from <c>DomainError</c> (or are such unions).</summary>
    public bool IsErrorUnion(ITypeSymbol? type) => IsErrorUnion(type, 0);

    /// <summary>A valid <c>TError</c>: a type parameter, a <c>DomainError</c>-derived type or an error union.</summary>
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
