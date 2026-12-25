using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Modularity;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Registers the OpenAPI document of the app (<c>Microsoft.AspNetCore.OpenApi</c>) with the Moderato conventions.
/// </summary>
public static class ModeratoOpenApiServiceCollectionExtensions
{
    private const string CombinedDocumentName = "v1";

    /// <summary>Adds the documents of a host with modules, after the last module: one per module with endpoints, named
    /// after it (<c>customer-care</c>), and the combined <c>v1</c>, whose schema names start with their module (its
    /// conventions: <c>AddModeratoOpenApi()</c>). The host passes <c>(name, configure) =>
    /// builder.Services.AddOpenApi(name, configure)</c>: that call must be in the host project.</summary>
    public static IHostApplicationBuilder AddModeratoOpenApiDocuments(
        this IHostApplicationBuilder builder,
        Action<string, Action<OpenApiOptions>> addOpenApi)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(addOpenApi);

        var documents = new ModuleDocuments(builder.GetModuleRegistry());
        builder.Services.AddSingleton(documents);
        addOpenApi(CombinedDocumentName, static _ => { });
        foreach (var document in documents.All)
        {
            addOpenApi(document.Name, options => options.ShouldInclude = document.Has);
            builder.Services.AddModeratoOpenApi(document.Name);
        }

        builder.Services.AddOptions<OpenApiOptions>(CombinedDocumentName)
            .Validate(
                _ => documents.HasEveryModule,
                "A module was added after AddModeratoOpenApiDocuments, so it has "
                + "no OpenAPI document. Call AddModeratoOpenApiDocuments after the last module.")
            .ValidateOnStart();
        return builder;
    }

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

        services.AddOptions<OpenApiOptions>(documentName)
            .Configure<IEnumerable<IStronglyTypedValueCatalog>, IServiceProvider>((
            options,
            catalogs,
            provider) =>
        {
            var documents = provider.GetService<ModuleDocuments>();
            var ids = IdSchemas.From(catalogs);
            var createReferenceId = options.CreateSchemaReferenceId;
            var names = new SchemaNames();
            options.CreateSchemaReferenceId = type =>
            {
                var clrType = Nullable.GetUnderlyingType(type.Type) ?? type.Type;
                if (ids.ContainsKey(clrType))
                    return null;

                var name = createReferenceId(type);
                if (documents is not null && documentName == CombinedDocumentName)
                    name = documents.Prefix(name, clrType);
                return names.Claim(name, clrType);
            };

            options.AddSchemaTransformer(new IdSchemaTransformer(ids));
            options.AddSchemaTransformer(new NumberSchemaTransformer());
            options.AddSchemaTransformer(new ProblemSchemaTransformer());
            options.AddOperationTransformer(new IdParameterTransformer(ids));
            options.AddOperationTransformer(new QueryParameterTransformer());
            options.AddOperationTransformer(new UnboundRouteParameterTransformer());
            options.AddOperationTransformer(new HeaderTransformer());
            options.AddOperationTransformer(new HeadOperationIdTransformer());
            options.AddOperationTransformer(new EditableItemsTransformer());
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
                + $"Call builder.Services.AddOpenApi(\"{documentName}\") in the host project (ASP.NET Core's XML "
                + "comment generator intercepts that call), or for a host with modules "
                + "builder.AddModeratoOpenApiDocuments((name, configure) => "
                + "builder.Services.AddOpenApi(name, configure)).")
            .ValidateOnStart();
        return services;
    }
}
