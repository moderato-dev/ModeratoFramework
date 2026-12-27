using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Moderato.Analyzers.DataAccess;

// A save: SaveChanges, SaveAggregateAsync, SaveVersionedAsync, or an async write method of a *Repository.
internal sealed class SaveCalls(
    Compilation compilation
)
{
    private const string AggregateSaves = "Moderato.EntityFrameworkCore.Concurrency.VersionedSaveExtensions";

    private static readonly string[] WritePrefixes = ["Save", "Add", "Update", "Delete", "Remove"];

    private readonly INamedTypeSymbol? _dbContext = compilation.GetTypeByMetadataName(
        "Microsoft.EntityFrameworkCore.DbContext");

    private readonly INamedTypeSymbol? _aggregateSaves = compilation.GetTypeByMetadataName(AggregateSaves);

    public static Location LocationOf(IInvocationOperation call) =>
        call.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
            ? access.Name.GetLocation()
            : call.Syntax.GetLocation();

    public bool IsSave(IInvocationOperation call)
    {
        var method = call.TargetMethod;
        var type = method.ContainingType;
        if (method.Name is "SaveChanges" or "SaveChangesAsync")
            return IsDbContext(type);

        if (_aggregateSaves is not null && SymbolEqualityComparer.Default.Equals(type, _aggregateSaves))
            return method.Name is "SaveAggregateAsync" or "SaveVersionedAsync";

        return type.Name.EndsWith("Repository", StringComparison.Ordinal)
            && method.Name.EndsWith("Async", StringComparison.Ordinal)
            && WritePrefixes.Any(prefix => method.Name.StartsWith(prefix, StringComparison.Ordinal));
    }

    private bool IsDbContext(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, _dbContext))
                return true;
        }

        return false;
    }
}
