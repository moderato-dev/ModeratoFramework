namespace Moderato.AspNetCore.Mcp;

/// <summary>Names of the meter, activity source, instruments and tags of MCP.
/// <c>AddModeratoServiceDefaults</c> collects them, and those of the SDK (<see cref="SdkName"/>).</summary>
public static class McpTelemetry
{
    /// <summary>The meter.</summary>
    public const string MeterName = "Moderato.Mcp";

    /// <summary>The activity source: only a span when the client names a trace of its own, to keep the use case in
    /// ours.</summary>
    public const string ActivitySourceName = "Moderato.Mcp";

    /// <summary>The activity source and meter of the SDK, which makes the span of each call.</summary>
    public const string SdkName = "Experimental.ModelContextProtocol";

    /// <summary>Counter: calls to a tool, tagged with the outcome.</summary>
    public const string CallsInstrument = "moderato.mcp.tool.calls";

    /// <summary>Counter: calls that did not succeed, tagged with the outcome.</summary>
    public const string ErrorsInstrument = "moderato.mcp.tool.errors";

    /// <summary>Histogram: duration of a call in seconds.</summary>
    public const string DurationInstrument = "moderato.mcp.tool.duration";

    /// <summary>Histogram: size of the answer in bytes, what the AI has to read.</summary>
    public const string AnswerSizeInstrument = "moderato.mcp.tool.answer_size";

    /// <summary>Tag: the tool, or <c>unknown</c> for a name the endpoint does not have.</summary>
    public const string ToolTag = "mcp.tool";

    /// <summary>Tag: the calling application (its client ID).</summary>
    public const string ApplicationTag = "mcp.application";

    /// <summary>Tag: <c>done</c>, <c>failed</c> (the use case or an argument), <c>refused</c> (no permission),
    /// <c>error</c> (unexpected) or <c>cancelled</c>.</summary>
    public const string OutcomeTag = "mcp.outcome";
}
