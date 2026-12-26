using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.Context;

namespace Moderato.AspNetCore.Mcp;

// Two SDK filters: Measure around the authorization filters, so it sees a refused call too; Audit inside them.
internal static class ObserveCalls
{
    private const string Allowed = "moderato.allowed";
    private const string Unexpected = "moderato.unexpected";

    private static readonly ActivitySource Source = new(McpTelemetry.ActivitySourceName);

    [Experimental("MCPEXP002")]
    public static async ValueTask<ResultOrAlternate<CallToolResult>> Measure(
        RequestContext<CallToolRequestParams> call,
        McpRequestHandler<CallToolRequestParams, ResultOrAlternate<CallToolResult>> next,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var outcome = ToolMetrics.Error;
        CallToolResult? answer = null;
        using var span = JoinTrace(call);
        try
        {
            var result = await next(call, cancellationToken);
            answer = result.Result;
            outcome = OutcomeOf(call, answer);
            return result;
        }
        catch (McpProtocolException) when (IsRefused(call))
        {
            outcome = ToolMetrics.Refused;
            var audit = call.Services!.GetRequiredService<ToolAudit>();
            using var scope = audit.Begin(ToolAudit.Refused, call);
            await audit.RecordAsync(ToolAudit.Refused, call, cancellationToken);
            if (await RefusedInApp.FindAsync(call, call.MatchedPrimitive) is { } inApp)
                throw inApp;

            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = ToolMetrics.Cancelled;
            throw;
        }
        finally
        {
            call.Services!.GetRequiredService<ToolMetrics>().Record(
                (call.MatchedPrimitive as McpServerTool)?.ProtocolTool.Name,
                call.Services!.GetService<ICurrentOrigin>()?.Origin.Application,
                outcome,
                Stopwatch.GetElapsedTime(started),
                answer);
        }
    }

    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Audit(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) => async (call, cancellationToken) =>
    {
        call.Items[Allowed] = true;
        var audit = call.Services!.GetRequiredService<ToolAudit>();
        using var scope = audit.Begin(ToolAudit.Called, call);
        try
        {
            await audit.RecordAsync(ToolAudit.Called, call, cancellationToken);
            return await next(call, cancellationToken);
        }
        catch (Exception)
        {
            // The SDK makes it an ordinary error answer before Measure sees it.
            call.Items[Unexpected] = true;
            throw;
        }
    };

    private static string OutcomeOf(RequestContext<CallToolRequestParams> call, CallToolResult? answer) =>
        call.Items.ContainsKey(Unexpected) ? ToolMetrics.Error
        : answer?.IsError == true ? ToolMetrics.Failed
        : ToolMetrics.Done;

    // The SDK makes its span in the trace a client names in `_meta`, with only a link to the HTTP request. Then a span
    // of our own keeps the use case, its queries and its audit in the trace of the request.
    private static Activity? JoinTrace(RequestContext<CallToolRequestParams> call)
    {
        var request = call.Services!.GetRequiredService<IHttpContextAccessor>()
            .HttpContext?.Features.Get<IHttpActivityFeature>()?.Activity;
        return request is null || Activity.Current is not { } current || current.TraceId == request.TraceId
            ? null
            : Source.StartActivity(
                $"{RequestMethods.ToolsCall} {call.Params.Name}",
                ActivityKind.Internal,
                request.Context,
                links: [new ActivityLink(current.Context)]);
    }

    private static bool IsRefused(RequestContext<CallToolRequestParams> call) =>
        call.MatchedPrimitive is McpServerTool && !call.Items.ContainsKey(Allowed);
}
