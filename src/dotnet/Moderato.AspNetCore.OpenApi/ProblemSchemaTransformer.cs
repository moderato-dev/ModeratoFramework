using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using MvcProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Moderato.AspNetCore.OpenApi;

// The document of every app shows these examples: they name no module, resource or error.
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
            "https://docs.example.com/errors/<code>");
        Member(properties, "title", JsonSchemaType.String, "The status phrase.", isValidation
            ? "One or more validation errors occurred."
            : "Unprocessable Entity");
        Member(properties, "status", JsonSchemaType.Integer, "The HTTP status.", isValidation ? 400 : 422);
        Member(
            properties,
            "detail",
            JsonSchemaType.String,
            "The error, translated to the request language.",
            isValidation ? "The value is not valid." : "At most 5 are allowed.");
        Member(
            properties,
            "instance",
            JsonSchemaType.String,
            "The request path.",
            "/api/<module>/<resource>");
        Member(
            properties,
            "code",
            JsonSchemaType.String,
            "The error code of a business error; also the translation key.",
            "<area>.<kebab-code>");
        Member(
            properties,
            "messageKey",
            JsonSchemaType.String,
            "The translation key of detail.",
            "<area>.<kebab-code>");
        Member(
            properties,
            "parameters",
            JsonSchemaType.Object,
            "The typed parameters of the error by placeholder name.",
            isValidation
                ? new JsonObject { ["reason"] = "invalid" }
                : new JsonObject { ["actual"] = 6, ["maximum"] = 5 });
        FieldErrors(properties);
        Member(
            properties,
            "traceId",
            JsonSchemaType.String,
            "The trace id of the request; quote it when reporting a problem.",
            "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01");
        if (isValidation)
        {
            Member(properties, "errors", JsonSchemaType.Object, "The validation errors by field.",
                new JsonObject { ["Name"] = new JsonArray("The value is not valid.") });
        }

        return Task.CompletedTask;
    }

    private static void FieldErrors(IDictionary<string, IOpenApiSchema> properties)
    {
        var item = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);
        Member(item, "field", JsonSchemaType.String, "The field of the request, as in errors.", "Items[0].Name");
        Member(item, "messageKey", JsonSchemaType.String, "The translation key of detail.", "<area>.<kebab-code>");
        Member(
            item,
            "parameters",
            JsonSchemaType.Object,
            "The typed parameters by placeholder name.",
            new JsonObject { ["maximum"] = 5 });
        Member(item, "detail", JsonSchemaType.String, "The message, translated to the request language.",
            "At most 5 are allowed.");
        properties["fieldErrors"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Array,
            Description = "The fields the problem is about, of a validation error and of a business error.",
            Items = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Properties = item,
                Required = new HashSet<string>(StringComparer.Ordinal) { "field", "detail" },
            },
            Examples =
            [
                new JsonArray(
                    new JsonObject
                    {
                        ["field"] = "Items[0].Name",
                        ["messageKey"] = "<area>.<kebab-code>",
                        ["parameters"] = new JsonObject { ["maximum"] = 5 },
                        ["detail"] = "At most 5 are allowed.",
                    }),
            ],
        };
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
