using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Registers the OpenAPI document of the app (<c>Microsoft.AspNetCore.OpenApi</c>) with the Moderato conventions.
/// </summary>
public static class ModeratoOpenApiServiceCollectionExtensions
{
    /// <summary>Adds the Moderato conventions to the document the host adds with <c>AddOpenApi(documentName)</c>: that
    /// call must be in the host project, or the start fails. <paramref name="configure"/> runs after the conventions.
    /// Serve it with <see cref="ModeratoOpenApiEndpointRouteBuilderExtensions.MapModeratoOpenApi"/>.</summary>
    /// <exception cref="ArgumentException">The document name is blank or not lowercase.</exception>
    public static IServiceCollection AddModeratoOpenApi(
        this IServiceCollection services,
        string documentName = "v1",
        Action<OpenApiOptions>? configure = null) =>
        AddModeratoOpenApi(services, documentName, configure, BuildTimeDocument.IsGenerating);

    internal static IServiceCollection AddModeratoOpenApi(
        this IServiceCollection services,
        string documentName,
        Action<OpenApiOptions>? configure,
        bool isGeneratingDocument)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        if (documentName.Any(char.IsUpper))
            throw new ArgumentException(
                "ASP.NET Core serves OpenAPI documents by lowercase name; use a lowercase document name.",
                nameof(documentName));

        // Replace, not TryAdd: ValidateOnStart may have registered the real validator already, or registers it later
        // with TryAdd.
        if (isGeneratingDocument)
        {
            services.Replace(ServiceDescriptor.Singleton<IAsyncStartupValidator, SkippedStartupValidation>());
#pragma warning disable SYSLIB0066 // See SkippedStartupValidation: the obsolete contract is replaced too.
            services.Replace(ServiceDescriptor.Singleton<IStartupValidator, SkippedStartupValidation>());
#pragma warning restore SYSLIB0066
        }

        services.AddOptions<OpenApiOptions>(documentName).Configure<IEnumerable<IStronglyTypedValueCatalog>>((
            options,
            catalogs) =>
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
            options.AddSchemaTransformer(new ProblemSchemaTransformer());
            options.AddOperationTransformer(new IdParameterTransformer(ids));
            options.AddOperationTransformer(new QueryParameterTransformer());
            options.AddOperationTransformer(new UnboundRouteParameterTransformer());
            options.AddOperationTransformer(new HeaderTransformer());
            options.AddOperationTransformer(new HeadOperationIdTransformer());
            configure?.Invoke(options);
        });
        // PostConfigure: after the host's AddOpenApi (the XML comment transformer) whichever call comes first.
        services.AddOptions<OpenApiOptions>(documentName).PostConfigure(options =>
        {
            var descriptions = new DescriptionTransformer();
            options.AddSchemaTransformer(new StringExampleSchemaTransformer());
            options.AddSchemaTransformer(descriptions);
            options.AddOperationTransformer(descriptions);
        });
        services.AddOptions<OpenApiOptions>(documentName)
            .Validate(NativeXmlComments.IsRegistered, $"The OpenAPI document '{documentName}' has no XML comment "
                + "transformer, so it would have no descriptions and examples. "
                + $"Call builder.Services.AddOpenApi(\"{documentName}\") in the host (ASP.NET Core's XML comment "
                    + "generator intercepts that call in the host project) next to AddModeratoOpenApi.")
            .ValidateOnStart();
        return services;
    }
}
