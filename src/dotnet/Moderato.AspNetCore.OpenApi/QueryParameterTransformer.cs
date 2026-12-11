using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Moderato.Contracts;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Query parameters bound with <c>[AsParameters]</c> get the description and example of their property. Initialized
/// <see cref="PageRequest"/> properties (<c>page</c>, <c>pageSize</c>) are optional with their default, as
/// <c>Moderato.AspNetCore.Endpoints</c> binds them.
/// </summary>
internal sealed class QueryParameterTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var method = context.Description.ActionDescriptor.EndpointMetadata.OfType<MethodInfo>().FirstOrDefault();
        if (method is null || operation.Parameters is not { Count: > 0 } parameters)
            return Task.CompletedTask;

        foreach (var bound in method.GetParameters().Where(parameter => parameter.IsDefined(typeof(AsParametersAttribute))))
        {
            var defaults = typeof(PageRequest).IsAssignableFrom(bound.ParameterType) && bound.ParameterType.GetConstructor(Type.EmptyTypes) is not null
                ? Activator.CreateInstance(bound.ParameterType)
                : null;
            foreach (var property in bound.ParameterType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var name = property.GetCustomAttribute<FromQueryAttribute>()?.Name ?? property.Name;
                if (parameters.OfType<OpenApiParameter>().FirstOrDefault(parameter => parameter.In == ParameterLocation.Query && string.Equals(parameter.Name, name, StringComparison.OrdinalIgnoreCase)) is not { } parameter)
                    continue;

                Document(parameter, property);
                if (defaults is not null && property.PropertyType.IsValueType && property.GetValue(defaults) is { } value && !value.Equals(Activator.CreateInstance(property.PropertyType)))
                {
                    parameter.Required = false;
                    if (parameter.Schema is OpenApiSchema schema)
                        schema.Default = JsonSerializer.SerializeToNode(value, property.PropertyType, JsonSerializerOptions.Web);
                }
            }
        }

        return Task.CompletedTask;
    }

    private static void Document(OpenApiParameter parameter, PropertyInfo property)
    {
        if (XmlDocs.Of(property) is not { } doc)
            return;

        parameter.Description ??= doc.Summary;
        if (parameter.Example is null && Examples.TryParse(doc.Example, parameter.Schema, out var example) && example is not null)
            parameter.Example = example;
    }
}
