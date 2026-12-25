using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers.Api;

internal static class EndpointTypes
{
    public const string Endpoint = "Moderato.AspNetCore.Endpoints.IEndpoint";

    public static bool IsInEndpoint(ISymbol? symbol, INamedTypeSymbol endpoint)
    {
        for (var type = symbol?.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.AllInterfaces.Any(item => SymbolEqualityComparer.Default.Equals(item, endpoint)))
                return true;
        }

        return false;
    }
}
