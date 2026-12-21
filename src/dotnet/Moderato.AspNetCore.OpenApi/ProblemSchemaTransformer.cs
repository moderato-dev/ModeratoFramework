using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using MvcProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Problem Details as Moderato writes them (RFC 9457 + <c>code</c>, <c>messageKey</c>, <c>parameters</c>,
/// <c>traceId</c>), with an example on every member so the contract-example convention holds for them too.
/// </summary>
internal sealed class ProblemSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.JsonPropertyInfo is not null || !typeof(MvcProblemDetails).IsAssignableFrom(
            context.JsonTypeInfo.Type))
            return Task.CompletedTask;

        var isValidation = typeof(HttpValidationProblemDetails).IsAssignableFrom(context.JsonTypeInfo.Type);
        var properties = schema.Properties ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        Member(
            properties,
            "type",
            JsonSchemaType.String,
            "A link to the documentation of the error.",
            "https://docs.example.com/errors/accounts.max-reached");
        Member(properties, "title", JsonSchemaType.String, "The status phrase.", isValidation
            ? "One or more validation errors occurred."
            : "Unprocessable Entity");
        Member(properties, "status", JsonSchemaType.Integer, "The HTTP status.", isValidation ? 400 : 422);
        Member(
            properties,
            "detail",
            JsonSchemaType.String,
            "The error, translated to the request language.",
            isValidation ? "The account name is not valid." : "A customer can have at most 5 accounts.");
        Member(
            properties,
            "instance",
            JsonSchemaType.String,
            "The request path.",
            "/api/banking/customers/42/accounts");
        Member(
            properties,
            "code",
            JsonSchemaType.String,
            "The error code of a business error; also the translation key.",
            isValidation ? "accounts.name-invalid" : "accounts.max-reached");
        Member(properties, "messageKey", JsonSchemaType.String, "The translation key of detail.", isValidation
            ? "accounts.name-invalid"
            : "accounts.max-reached");
        Member(
            properties,
            "parameters",
            JsonSchemaType.Object,
            "The typed parameters of the error by placeholder name.",
            isValidation
                ? new JsonObject { ["reason"] = "invalidCharacters" }
                : new JsonObject { ["actual"] = 6, ["maximum"] = 5 });
        Member(
            properties,
            "traceId",
            JsonSchemaType.String,
            "The trace id of the request; quote it when reporting a problem.",
            "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01");
        if (isValidation)
        {
            Member(properties, "errors", JsonSchemaType.Object, "The validation errors by field.",
                new JsonObject { ["Name"] = new JsonArray("The account name is not valid.") });
        }

        return Task.CompletedTask;
    }

    private static void Member(
        IDictionary<string, IOpenApiSchema> properties,
        string name,
        JsonSchemaType type,
        string description,
        JsonNode example)
    {
        if (!properties.TryGetValue(name, out var existing) || existing is not OpenApiSchema schema)
        {
            // Absent rather than null when they do not apply (an unexpected error has no code).
            schema = new OpenApiSchema { Type = type };
            if (type == JsonSchemaType.Object && name == "parameters")
                schema.AdditionalProperties = new OpenApiSchema();
            properties[name] = schema;
        }

        schema.Description ??= description;
        schema.Examples = [example];
    }
}
