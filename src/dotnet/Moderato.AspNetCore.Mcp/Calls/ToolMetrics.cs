using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.Text;
using ModelContextProtocol.Protocol;

namespace Moderato.AspNetCore.Mcp;

internal sealed class ToolMetrics
{
    public const string Done = "done";
    public const string Failed = "failed";
    public const string Refused = "refused";
    public const string Error = "error";
    public const string Cancelled = "cancelled";

    private readonly Counter<long> _calls;
    private readonly Counter<long> _errors;
    private readonly Histogram<double> _duration;
    private readonly Histogram<long> _answerSize;

    [SuppressMessage("Reliability", "CA2000", Justification = "The factory disposes its meters.")]
    public ToolMetrics(IMeterFactory meters)
    {
        var meter = meters.Create(McpTelemetry.MeterName);
        _calls = meter.CreateCounter<long>(McpTelemetry.CallsInstrument, "{call}", "Calls to a tool.");
        _errors = meter.CreateCounter<long>(
            McpTelemetry.ErrorsInstrument,
            "{call}",
            "Calls to a tool that did not succeed.");
        _duration = meter.CreateHistogram<double>(McpTelemetry.DurationInstrument, "s", "Duration of a call.");
        _answerSize = meter.CreateHistogram<long>(
            McpTelemetry.AnswerSizeInstrument,
            "By",
            "Size of the answer of a call.");
    }

    public void Record(string? tool, string? application, string outcome, TimeSpan duration, CallToolResult? answer)
    {
        var tags = new TagList
        {
            { McpTelemetry.ToolTag, tool ?? "unknown" },
            { McpTelemetry.ApplicationTag, application },
            { McpTelemetry.OutcomeTag, outcome },
        };
        _calls.Add(1, tags);
        if (outcome != Done)
            _errors.Add(1, tags);

        _duration.Record(duration.TotalSeconds, tags);
        if (answer is not null)
            _answerSize.Record(answer.Content.Sum(SizeOf), tags);
    }

    // The structured content repeats the text.
    private static long SizeOf(ContentBlock content) => content switch
    {
        TextContentBlock text => Encoding.UTF8.GetByteCount(text.Text),
        ImageContentBlock image => image.Data.Length,
        AudioContentBlock audio => audio.Data.Length,
        EmbeddedResourceBlock { Resource: TextResourceContents text } => Encoding.UTF8.GetByteCount(text.Text),
        EmbeddedResourceBlock { Resource: BlobResourceContents blob } => blob.Blob.Length,
        _ => 0,
    };
}
