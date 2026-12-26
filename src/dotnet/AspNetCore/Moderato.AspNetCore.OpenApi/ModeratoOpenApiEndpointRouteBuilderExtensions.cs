using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Scalar.AspNetCore;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>Serves the OpenAPI document and the Scalar UI.</summary>
public static class ModeratoOpenApiEndpointRouteBuilderExtensions
{
    /// <summary>Maps the document at <c>/openapi/{documentName}.json</c> (<c>MapOpenApi</c>) and the Scalar UI at
    /// <c>/scalar/{documentName}</c>. Both are excluded from the document. Whether to serve them in production is the
    /// host's choice.</summary>
    /// <param name="app">The app.</param>
    /// <returns>The same app, for chaining.</returns>
    public static IEndpointRouteBuilder MapModeratoOpenApi(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapOpenApi();
        app.MapScalarApiReference(static (options, context) =>
        {
            var nonce = RandomNumberGenerator.GetHexString(32);
            options.WithNonce(nonce);
            context.Response.Headers.ContentSecurityPolicy = ScalarPolicy(nonce);
        });
        return app;
    }

    // The page starts with an inline script; an endpoint's own policy wins over the host's (ADR-0032).
    private static string ScalarPolicy(string nonce) =>
        $"default-src 'none'; script-src 'self' 'nonce-{nonce}'; style-src 'self' 'unsafe-inline'; img-src 'self' "
        + "data:; font-src 'self' data:; connect-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors "
        + "'none'";
}
