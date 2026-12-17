using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>Registers the OpenAPI document of the app (<c>Microsoft.AspNetCore.OpenApi</c>) with the Moderato conventions.</summary>
public static class ModeratoOpenApiServiceCollectionExtensions
{
    /// <summary>
    /// Adds the OpenAPI document (<c>AddOpenApi</c>, OpenAPI 3.2) with: typed IDs as their primitive (from every registered
    /// <see cref="IStronglyTypedValueCatalog"/>, inline, also in routes and query strings); XML doc <c>&lt;summary&gt;</c> and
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
    /// <remarks>During the build-time document run (<see cref="BuildTimeDocument.IsGenerating"/>) the start-up validation of options is skipped.</remarks>
    public static IServiceCollection AddModeratoOpenApi(this IServiceCollection services, string documentName = "v1", Action<OpenApiOptions>? configure = null) =>
        AddModeratoOpenApi(services, documentName, configure, BuildTimeDocument.IsGenerating);

    internal static IServiceCollection AddModeratoOpenApi(this IServiceCollection services, string documentName, Action<OpenApiOptions>? configure, bool isGeneratingDocument)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        if (documentName.Any(char.IsUpper))
            throw new ArgumentException("ASP.NET Core serves OpenAPI documents by lowercase name; use a lowercase document name.", nameof(documentName));

        // Replace, not TryAdd: ValidateOnStart may have registered the real validator already, or registers it later with TryAdd.
        if (isGeneratingDocument)
        {
            services.Replace(ServiceDescriptor.Singleton<IAsyncStartupValidator, SkippedStartupValidation>());
#pragma warning disable SYSLIB0066 // See SkippedStartupValidation: the obsolete contract is replaced too.
            services.Replace(ServiceDescriptor.Singleton<IStartupValidator, SkippedStartupValidation>());
#pragma warning restore SYSLIB0066
        }

        services.AddOpenApi(documentName);
        services.AddOptions<OpenApiOptions>(documentName).Configure<IEnumerable<IStronglyTypedValueCatalog>>((options, catalogs) =>
        {
            var ids = IdSchemas.From(catalogs);
            var createReferenceId = options.CreateSchemaReferenceId;
            var names = new SchemaNames();
            options.CreateSchemaReferenceId = type =>
            {
                var clrType = Nullable.GetUnderlyingType(type.Type) ?? type.Type;
                return ids.ContainsKey(clrType) ? null : names.Claim(createReferenceId(type), clrType);
            };

            options.AddSchemaTransformer(new IdSchemaTransformer(ids));
            options.AddSchemaTransformer(new NumberSchemaTransformer());
            options.AddSchemaTransformer(new XmlDocSchemaTransformer());
            options.AddSchemaTransformer(new ProblemSchemaTransformer());
            options.AddOperationTransformer(new IdParameterTransformer(ids));
            options.AddOperationTransformer(new QueryParameterTransformer());
            options.AddOperationTransformer(new HeaderTransformer());
            options.AddOperationTransformer(new HeadOperationIdTransformer());
            configure?.Invoke(options);
        });
        return services;
    }
}
