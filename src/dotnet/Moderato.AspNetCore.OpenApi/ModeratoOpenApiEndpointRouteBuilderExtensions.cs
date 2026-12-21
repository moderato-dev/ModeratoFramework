using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Scalar.AspNetCore;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>Serves the OpenAPI document and the Scalar UI.</summary>
public static class ModeratoOpenApiEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the document at <c>/openapi/{documentName}.json</c> (<c>MapOpenApi</c>) and the Scalar UI at
    /// <c>/scalar/{documentName}</c>. Both are excluded from the document. Whether to serve them in production is the
    /// host's choice.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The same app, for chaining.</returns>
    public static IEndpointRouteBuilder MapModeratoOpenApi(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapOpenApi();
        app.MapScalarApiReference();
        return app;
    }
}
