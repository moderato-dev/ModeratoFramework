using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.Results;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Mcp;

// SDK filters around each call: what is wrong becomes an answer the client can act on (field, rule, solution).
// Registered after the authorization filters, so a refused caller learns nothing.
internal static class AnswerErrors
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> OfTool(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) => async (call, cancellationToken) =>
    {
        var services = call.Services!;
        var problems = await services.GetRequiredService<ToolArguments>().CheckAsync(call, cancellationToken);
        if (problems.Count > 0)
            return ErrorOf(problems);

        try
        {
            return await next(call, cancellationToken);
        }
        catch (UseCaseFailedException failed)
        {
            return ErrorOf([services.GetRequiredService<ProblemText>().Of(failed.Failure)]);
        }
        catch (UnitArchivedException)
        {
            return ErrorOf(
                [services.GetRequiredService<ProblemText>().OfCode(
                    UnitArchivedException.Code,
                    field: null,
                    McpProblemCodes.ReadState)]);
        }
    };

    public static McpRequestHandler<ReadResourceRequestParams, ReadResourceResult> OfResource(
        McpRequestHandler<ReadResourceRequestParams, ReadResourceResult> next) => async (read, cancellationToken) =>
    {
        try
        {
            return await next(read, cancellationToken);
        }
        catch (UseCaseFailedException failed)
        {
            throw new McpProtocolException(
                ProblemText.ToJson([read.Services!.GetRequiredService<ProblemText>().Of(failed.Failure)]),
                failed.Failure.Error is NotFoundError ? McpErrorCode.ResourceNotFound : McpErrorCode.InvalidParams);
        }
    };

    // Text only: structured content must follow the output schema, and clients refuse an answer that does not.
    private static CallToolResult ErrorOf(IReadOnlyList<Problem> problems) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = ProblemText.ToJson(problems) }] };
}
