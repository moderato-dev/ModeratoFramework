using System.Text.RegularExpressions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

// A route parameter no handler argument binds (one of a group's prefix) is left out by ASP.NET Core; without it the
// path template is invalid OpenAPI and client generators cannot fill it.
internal sealed partial class UnboundRouteParameterTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var described = operation.Parameters?
            .Where(parameter => parameter.In == ParameterLocation.Path)
            .Select(parameter => parameter.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        foreach (Match match in RouteParameterRegex().Matches(context.Description.RelativePath ?? string.Empty))
        {
            var name = match.Groups[1].Value;
            if (!described.Add(name))
                continue;

            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = name,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }

        return Task.CompletedTask;
    }

    [GeneratedRegex(@"\{\*{0,2}([A-Za-z0-9_]+)", RegexOptions.CultureInvariant)]
    private static partial Regex RouteParameterRegex();
}
