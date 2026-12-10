using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Ids;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>Registers the OpenAPI document of the app (<c>Microsoft.AspNetCore.OpenApi</c>) with the Moderato conventions.</summary>
public static class ModeratoOpenApiServiceCollectionExtensions
{
    /// <summary>
    /// Adds the OpenAPI document (<c>AddOpenApi</c>, OpenAPI 3.2) with: typed IDs as their primitive (from every registered
    /// <see cref="IIdCatalog"/>, inline, also in routes and query strings); XML doc <c>&lt;summary&gt;</c> and
    /// <c>&lt;example&gt;</c> of contract types and properties, read at runtime from the XML files next to the assemblies;
    /// Problem Details schemas with <c>code</c>, <c>messageKey</c>, <c>parameters</c>, <c>traceId</c>; <c>[AsParameters]</c>
    /// paging parameters optional with their defaults; numbers typed as numbers only. Serve it with
    /// <see cref="ModeratoOpenApiEndpointRouteBuilderExtensions.MapModeratoOpenApi"/>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="documentName">The document name, lowercase (served at <c>/openapi/{documentName}.json</c>).</param>
    /// <param name="configure">Further options (title, transformers), applied after the Moderato ones.</param>
    /// <returns>The same services, for chaining.</returns>
    /// <exception cref="ArgumentException">The document name is blank or not lowercase.</exception>
    public static IServiceCollection AddModeratoOpenApi(this IServiceCollection services, string documentName = "v1", Action<OpenApiOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        if (documentName.Any(char.IsUpper))
            throw new ArgumentException("ASP.NET Core serves OpenAPI documents by lowercase name; use a lowercase document name.", nameof(documentName));

        services.AddOpenApi(documentName);
        services.AddOptions<OpenApiOptions>(documentName).Configure<IEnumerable<IIdCatalog>>((options, catalogs) =>
        {
            var ids = IdSchemas.From(catalogs);
            var createReferenceId = options.CreateSchemaReferenceId;
            options.CreateSchemaReferenceId = type => ids.ContainsKey(Nullable.GetUnderlyingType(type.Type) ?? type.Type) ? null : createReferenceId(type);

            options.AddSchemaTransformer(new IdSchemaTransformer(ids));
            options.AddSchemaTransformer(new NumberSchemaTransformer());
            options.AddSchemaTransformer(new XmlDocSchemaTransformer());
            options.AddSchemaTransformer(new ProblemSchemaTransformer());
            options.AddOperationTransformer(new IdParameterTransformer(ids));
            options.AddOperationTransformer(new QueryParameterTransformer());
            options.AddOperationTransformer(new HeaderTransformer());
            configure?.Invoke(options);
        });
        return services;
    }
}
