using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>The OpenAPI document in process: for convention tests, the drift check and tooling.</summary>
public static class OpenApiDocuments
{
    /// <summary>Builds the document as <c>/openapi/{documentName}.json</c> serves it.</summary>
    /// <param name="services">The app's services (<c>app.Services</c>, <c>factory.Services</c>).</param>
    /// <param name="documentName">The document name.</param>
    /// <param name="cancellationToken">Cancels building.</param>
    /// <returns>The document.</returns>
    public static Task<OpenApiDocument> GetAsync(IServiceProvider services, string documentName = "v1", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var provider = services.GetKeyedService<IOpenApiDocumentProvider>(documentName)
            ?? throw new InvalidOperationException($"No OpenAPI document '{documentName}'. Register it with services.AddOpenApi(\"{documentName}\") and services.AddModeratoOpenApi(\"{documentName}\").");
        return provider.GetOpenApiDocumentAsync(cancellationToken);
    }

    /// <summary>The document as JSON in its configured OpenAPI version (3.2 by default): the file clients are generated from.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="documentName">The document name.</param>
    /// <param name="cancellationToken">Cancels building.</param>
    /// <returns>The JSON.</returns>
    public static async Task<string> GetJsonAsync(IServiceProvider services, string documentName = "v1", CancellationToken cancellationToken = default)
    {
        var document = await GetAsync(services, documentName, cancellationToken).ConfigureAwait(false);
        var version = services.GetRequiredService<IOptionsMonitor<OpenApiOptions>>().Get(documentName).OpenApiVersion;
        return await document.SerializeAsJsonAsync(version, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Every property of every component schema and whether it has an example: the input of
    /// <c>ApiConventions.EveryContractPropertyHasAnExample</c> (<c>.Select(p =&gt; new SchemaProperty(p.Schema, p.Property, p.HasExample))</c>).
    /// A property that refers to another component (or is a list or map of one) counts as having one; that component's properties are listed themselves.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The properties, ordered by schema and property name.</returns>
    public static IReadOnlyList<OpenApiSchemaProperty> SchemaProperties(OpenApiDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. (document.Components?.Schemas ?? new Dictionary<string, IOpenApiSchema>())
            .SelectMany(schema => (schema.Value.Properties ?? new Dictionary<string, IOpenApiSchema>())
                .Select(property => new OpenApiSchemaProperty(schema.Key, property.Key, Examples.Has(property.Value))))
            .OrderBy(property => property.Schema, StringComparer.Ordinal)
            .ThenBy(property => property.Property, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Every response with an <c>ETag</c> header and a JSON body, and whether that body has an integer <c>version</c> property: the input of
    /// <c>ApiConventions.ETagResponsesCarryAVersion</c> (<c>.Select(r =&gt; new ETagResponse(r.Operation, r.HasVersion))</c>). Editable list items are not checked.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The responses, ordered by operation.</returns>
    public static IReadOnlyList<OpenApiETagResponse> ETagResponses(OpenApiDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. (document.Paths ?? [])
            .SelectMany(path => (path.Value.Operations ?? [])
                .SelectMany(operation => (operation.Value.Responses ?? [])
                    .Where(response => response.Value.Headers?.Keys.Any(name => string.Equals(name, "ETag", StringComparison.OrdinalIgnoreCase)) == true)
                    .Select(response => (response.Value.Content is { } content && content.TryGetValue("application/json", out var json) ? json.Schema : null))
                    .Where(schema => schema is not null)
                    .Select(schema => new OpenApiETagResponse($"{operation.Key.Method.ToUpperInvariant()} {path.Key}", HasIntegerVersion(schema!)))))
            .DistinctBy(response => response.Operation)
            .OrderBy(response => response.Operation, StringComparer.Ordinal)];
    }

    private static bool HasIntegerVersion(IOpenApiSchema schema) =>
        schema.Properties?.TryGetValue("version", out var version) == true && version.Type?.HasFlag(JsonSchemaType.Integer) == true;
}
