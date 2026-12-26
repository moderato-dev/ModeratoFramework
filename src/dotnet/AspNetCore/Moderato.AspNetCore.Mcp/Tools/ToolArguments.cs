using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.StronglyTypedValues.Json;

namespace Moderato.AspNetCore.Mcp;

// Checks the arguments of a call as an endpoint checks its request: known, complete, readable, data annotations. The
// SDK only answers "an error occurred" to a call it cannot read.
internal sealed class ToolArguments(
    McpJson json,
    ProblemText text,
    IOptions<ValidationOptions> validation
)
{
    private readonly ConcurrentDictionary<McpServerTool, IReadOnlyList<ParameterInfo>> _parameters = new();

    public async Task<IReadOnlyList<Problem>> CheckAsync(
        RequestContext<CallToolRequestParams> call,
        CancellationToken cancellationToken)
    {
        if (call.MatchedPrimitive is not McpServerTool tool)
            return [];

        var parameters = _parameters.GetOrAdd(tool, ParametersOf);
        var given = call.Params.Arguments ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        List<Problem> problems = [.. Unknown(given.Keys, parameters)];
        foreach (var parameter in parameters)
        {
            if (given.TryGetValue(parameter.Name!, out var value))
                await CheckAsync(parameter, value, call.Services!, problems, cancellationToken);
            else if (!parameter.HasDefaultValue)
                problems.Add(
                    text.OfCode(McpProblemCodes.ArgumentMissing, parameter.Name, McpProblemCodes.AddArgument));
        }

        return problems;
    }

    // What the SDK left out of the schema is a service, not an argument.
    private static List<ParameterInfo> ParametersOf(McpServerTool tool) =>
        tool.Metadata.OfType<MethodInfo>().FirstOrDefault() is { } method
        && tool.ProtocolTool.InputSchema.TryGetProperty("properties", out var properties)
            ? [.. method.GetParameters().Where(parameter => properties.TryGetProperty(parameter.Name!, out _))]
            : [];

    private IEnumerable<Problem> Unknown(IEnumerable<string> given, IReadOnlyList<ParameterInfo> parameters) =>
        given.Where(name => parameters.All(parameter => parameter.Name != name))
            .Select(name => text.OfCode(
                McpProblemCodes.ArgumentUnknown,
                name,
                McpProblemCodes.UseKnownArguments,
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["count"] = parameters.Count,
                    ["arguments"] = string.Join(", ", parameters.Select(parameter => parameter.Name)),
                }));

    private async Task CheckAsync(
        ParameterInfo parameter,
        JsonElement given,
        IServiceProvider services,
        List<Problem> problems,
        CancellationToken cancellationToken)
    {
        object? value;
        try
        {
            value = given.Deserialize(json.Options.GetTypeInfo(parameter.ParameterType));
        }
        catch (JsonException unreadable)
        {
            var field = FieldOf(parameter.Name!, unreadable.Path);
            problems.Add(unreadable is ValueObjectJsonException invalid
                ? text.OfArgument(invalid.Error, field)
                : text.OfCode(McpProblemCodes.ValueInvalid, field, McpProblemCodes.FollowSchema));
            return;
        }

        if (value is null && new NullabilityInfoContext().Create(parameter).ReadState == NullabilityState.NotNull)
        {
            problems.Add(text.OfCode(McpProblemCodes.ArgumentMissing, parameter.Name, McpProblemCodes.AddArgument));
            return;
        }

        if (!validation.Value.TryGetValidatableParameterInfo(parameter, out var rules))
            return;

        var context = new ValidateContext { ValidationOptions = validation.Value, ServiceProvider = services };
        await rules.ValidateAsync(value, context, cancellationToken);
        if (context.ValidationErrors is { } errors)
        {
            problems.AddRange(
                from error in errors
                let field = FieldOf(parameter.Name!, error.Key)
                from detail in error.Value
                select text.OfRule(detail.ErrorMessage!, field));
        }
    }

    // The input name of "$.lines[0].count" (JSON) or "Lines[0].Count" (validation): request.lines[0].count.
    private string FieldOf(string parameter, string? path)
    {
        var segments = (path ?? "$").Split('.').Where(segment => segment is not ("$" or "")).ToList();
        if (segments.Count > 0 && segments[0].Split('[')[0] is var first && (first == parameter || first == "$"))
            segments[0] = parameter + segments[0][first.Length..];
        else
            segments.Insert(0, parameter);

        var naming = json.Options.PropertyNamingPolicy;
        return string.Join('.', segments.Take(1).Concat(
            segments.Skip(1).Select(segment => naming?.ConvertName(segment) ?? segment)));
    }
}
