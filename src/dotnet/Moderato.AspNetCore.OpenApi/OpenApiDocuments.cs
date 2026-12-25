using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>The OpenAPI document in process: for convention tests, the drift check and tooling.</summary>
public static class OpenApiDocuments
{
    /// <summary>The names of the module documents (<c>AddModeratoOpenApiDocuments</c>), without the combined one: the
    /// build writes each as <c>openapi/{name}.json</c>.</summary>
    public static IReadOnlyList<string> ModuleNames(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return [.. (services.GetService<ModuleDocuments>()?.All ?? []).Select(document => document.Name)];
    }

    /// <summary>Builds the document as <c>/openapi/{documentName}.json</c> serves it.</summary>
    /// <param name="services">The app's services (<c>app.Services</c>, <c>factory.Services</c>).</param>
    /// <param name="documentName">The document name.</param>
    /// <param name="cancellationToken">Cancels building.</param>
    /// <returns>The document.</returns>
    public static Task<OpenApiDocument> GetAsync(
        IServiceProvider services,
        string documentName = "v1",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var provider = services.GetKeyedService<IOpenApiDocumentProvider>(documentName)
            ?? throw new InvalidOperationException(
                $"No OpenAPI document '{documentName}'. Register it with services.AddOpenApi(\"{documentName}\") and "
                + $"services.AddModeratoOpenApi(\"{documentName}\").");
        return provider.GetOpenApiDocumentAsync(cancellationToken);
    }

    /// <summary>The document as JSON in its configured OpenAPI version (3.2 by default): the file clients are generated
    /// from.</summary>
    /// <returns>The JSON.</returns>
    public static async Task<string> GetJsonAsync(
        IServiceProvider services,
        string documentName = "v1",
        CancellationToken cancellationToken = default)
    {
        var document = await GetAsync(services, documentName, cancellationToken).ConfigureAwait(false);
        var version = services.GetRequiredService<IOptionsMonitor<OpenApiOptions>>().Get(documentName).OpenApiVersion;
        return await document.SerializeAsJsonAsync(version, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Every property of every component schema and whether it has an example: the input of
    /// <c>ApiConventions.EveryContractPropertyHasAnExample</c>. A reference to another component counts as having
    /// one.</summary>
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

    /// <summary>Every JSON response with an <c>ETag</c> header, and whether its body has an integer <c>version</c>; for
    /// an operation that declares editable items (<c>x-moderato-editable-items</c>) its 2xx JSON responses too, judged
    /// on the item schema (the array, or the <c>items</c> array of a paged result). The input of
    /// <c>ApiConventions.ETagResponsesCarryAVersion</c>. Reads the schema's own properties only, not <c>allOf</c>,
    /// <c>oneOf</c> or <c>anyOf</c>.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The responses, ordered by operation.</returns>
    public static IReadOnlyList<OpenApiETagResponse> ETagResponses(OpenApiDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. (document.Paths ?? [])
            .SelectMany(path => (path.Value.Operations ?? [])
                .SelectMany(
                    operation => ETagResponsesOf(
                        operation.Value,
                        $"{operation.Key.Method.ToUpperInvariant()} {path.Key}")))
            .OrderBy(response => response.Operation, StringComparer.Ordinal)];
    }

    private static IEnumerable<OpenApiETagResponse> ETagResponsesOf(OpenApiOperation operation, string name)
    {
        var editable = operation.Extensions?.ContainsKey(EditableItemsMetadata.ExtensionName) == true;
        foreach (var (status, response) in operation.Responses ?? [])
        {
            var hasETag = response.Headers?.Keys.Any(
                header => string.Equals(header, "ETag", StringComparison.OrdinalIgnoreCase)) == true;
            var isSuccess = status.Length == 3 && status[0] == '2';
            var items = editable && isSuccess;
            if (!hasETag && !items)
                continue;

            if (response.Content is not { } content || !content.TryGetValue("application/json", out var json)
                || json.Schema is not { } schema)
            {
                continue;
            }

            if (hasETag)
                yield return new OpenApiETagResponse($"{name} {status}", HasIntegerVersion(schema));

            if (items && ItemSchema(schema) is { } item)
                yield return new OpenApiETagResponse($"{name} {status} items", HasIntegerVersion(item));
        }
    }

    private static IOpenApiSchema? ItemSchema(IOpenApiSchema schema) =>
        schema.Items ?? (schema.Properties?.TryGetValue("items", out var items) == true ? items.Items : null);

    private static bool HasIntegerVersion(IOpenApiSchema schema) =>
        schema.Properties?.TryGetValue("version", out var version) == true && version.Type?.HasFlag(
            JsonSchemaType.Integer) == true;
}
