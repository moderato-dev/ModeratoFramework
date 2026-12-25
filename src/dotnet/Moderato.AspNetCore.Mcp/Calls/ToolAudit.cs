using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.AspNetCore.Mcp;

// Who, application, channel, tenant, unit and trace come from the scope of the call, as for every audit record.
internal sealed class ToolAudit(
    McpEndpoints endpoints,
    IAuditScopeFactory scopes,
    IOptions<ModeratoMcpOptions> options
)
{
    public const string Called = "audit.mcp.tool-called";
    public const string Refused = "audit.mcp.tool-refused";

    private const string AiModel = "aiModel";
    private const int MaximumModelLength = 100;

    // Current while the use case runs. The record of the call is a child of this scope (IAuditRecorder), next to what
    // the use case changes: they share this scope, the changes are not children of the record.
    public IAuditScope Begin(string key, RequestContext<CallToolRequestParams> call)
    {
        var scope = scopes.Begin(key, ParametersOf(call));
        if (ModelOf(call.Params.Meta) is { } model)
            scope.Extend(AiModel, model);
        return scope;
    }

    // Before the use case runs: a call that cannot be recorded does not happen.
    public async Task RecordAsync(
        string key,
        RequestContext<CallToolRequestParams> call,
        CancellationToken cancellationToken)
    {
        if (call.MatchedPrimitive is McpServerTool tool
            && endpoints.ModuleOf(tool) is { } module
            && options.Value.IsAudited(module))
        {
            await call.Services!.GetRequiredKeyedService<IAuditRecorder>(module)
                .RecordAndSaveAsync(key, ParametersOf(call), cancellationToken: cancellationToken);
        }
    }

    private static Dictionary<string, AuditValue> ParametersOf(RequestContext<CallToolRequestParams> call) =>
        new() { ["tool"] = call.Params.Name };

    // Whatever the client says: no more than a short text.
    private string? ModelOf(JsonObject? meta) =>
        meta?[options.Value.AiModelMetaKey] is JsonValue value
        && value.GetValueKind() == JsonValueKind.String
        && value.GetValue<string>().Trim() is { Length: > 0 and <= MaximumModelLength } model
        && !model.Any(char.IsControl)
            ? model
            : null;
}
