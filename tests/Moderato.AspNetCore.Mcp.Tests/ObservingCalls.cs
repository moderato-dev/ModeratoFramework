using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class ObservingCalls
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_call_is_recorded_in_the_module_of_the_tool_with_application_and_channel()
    {
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync(WatchedModule.Use);

        await client.CallToolAsync("look", cancellationToken: Cancel);
        await client.CallToolAsync("look", OrdersApp.Arguments(new { wrong = 1 }), cancellationToken: Cancel);

        Assert.Equal(2, app.Calls.All.Count);
        var call = app.Calls.All.First();
        Assert.Equal(("watched", "audit.mcp.tool-called"), (call.Module, call.Key));
        Assert.Equal((AuditValue)"look", call.Tool);
        Assert.Equal(("user-1", "mcp"), (call.UserId, call.Origin.Channel));
        Assert.NotNull(call.Origin.Application);
    }

    [Fact]
    public async Task A_refused_call_is_recorded_as_refused()
    {
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync();

        await Assert.ThrowsAsync<McpProtocolException>(
            () => client.CallToolAsync("look", cancellationToken: Cancel).AsTask());

        Assert.Equal("audit.mcp.tool-refused", Assert.Single(app.Calls.All).Key);
    }

    [Fact]
    public async Task A_call_that_cannot_be_recorded_does_not_happen()
    {
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync(WatchedModule.Use);
        app.Calls.Failure = new InvalidOperationException("no database");

        var answer = await client.CallToolAsync("look", cancellationToken: Cancel);

        Assert.True(answer.IsError);
        Assert.DoesNotContain("audit.", UsingToolsWithPermissions.TextOf(answer), StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_the_use_case_changes_belongs_to_the_call()
    {
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync(WatchedModule.Use);

        var answer = await client.CallToolAsync("look", cancellationToken: Cancel);

        Assert.StartsWith("audit.mcp.tool-called", UsingToolsWithPermissions.TextOf(answer), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_ai_model_is_recorded_when_the_client_reports_it()
    {
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync(WatchedModule.Use);

        await CallAsync(client, new JsonObject { ["gen_ai.request.model"] = "large-5" });
        await CallAsync(client, new JsonObject { ["gen_ai.request.model"] = 5 });
        await CallAsync(client, new JsonObject { ["gen_ai.request.model"] = new string('a', 101) });
        await CallAsync(client, []);

        Assert.Equal(["large-5", null, null, null], app.Calls.All.Select(call => call.AiModel));
    }

    [Fact]
    public async Task A_module_without_audit_stops_the_start_until_the_host_chooses()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => TestApp.StartAsync(
            app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<UnauditedModule>()),
            builder => builder.AddModule<UnauditedModule>()));
        await using var app = await TestApp.StartAsync(
            app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<UnauditedModule>()),
            builder =>
            {
                builder.AddModule<UnauditedModule>();
                builder.AddModeratoMcp(mcp => mcp.WithoutAudit("unaudited"));
            });
        await using var client = await app.ConnectAsync(WatchedModule.Use);

        await client.CallToolAsync("look", cancellationToken: Cancel);

        Assert.Contains("WithoutAudit(\"unaudited\")", refused.Message, StringComparison.Ordinal);
        Assert.Empty(app.Calls.All);
    }

    [Fact]
    public async Task Calls_errors_duration_and_answer_size_are_measured_per_tool_and_application()
    {
        await using var app = await StartAsync();
        var measured = new Measured(app.Services.GetRequiredService<IMeterFactory>());
        using var _ = measured;
        await using var client = await app.ConnectAsync(WatchedModule.Use);

        var answer = await client.CallToolAsync("look", cancellationToken: Cancel);
        await client.CallToolAsync("look", OrdersApp.Arguments(new { wrong = 1 }), cancellationToken: Cancel);
        await client.CallToolAsync("break", cancellationToken: Cancel);
        await Assert.ThrowsAsync<McpProtocolException>(
            () => client.CallToolAsync("hidden", cancellationToken: Cancel).AsTask());

        Assert.Equal(
            [("look", "done"), ("look", "failed"), ("break", "error"), ("hidden", "refused")],
            measured.Of(McpTelemetry.CallsInstrument).Select(point => (point.Tool, point.Outcome)));
        Assert.Equal(
            ["failed", "error", "refused"],
            measured.Of(McpTelemetry.ErrorsInstrument).Select(point => point.Outcome));
        Assert.Equal(4, measured.Of(McpTelemetry.DurationInstrument).Count);
        Assert.Equal(
            UsingToolsWithPermissions.TextOf(answer).Length,
            measured.Of(McpTelemetry.AnswerSizeInstrument)[0].Value);
        Assert.All(measured.Of(McpTelemetry.CallsInstrument), point => Assert.NotNull(point.Application));
    }

    [Fact]
    public async Task A_call_is_one_trace_from_the_request_to_the_use_case()
    {
        using var spans = new Spans();
        await using var app = await StartAsync();
        using var client = app.CreateHttpClient(permissions: WatchedModule.Use);

        var answer = await RawCall.SendAsync(client, new { name = "look" });

        var request = Assert.Single(spans.Started, span => span.Source.Name == "Microsoft.AspNetCore"
            && answer.Contains(span.TraceId.ToHexString(), StringComparison.Ordinal));
        Assert.Contains(spans.Started, span => IsCall(span) && span.TraceId == request.TraceId);
        Assert.DoesNotContain(spans.Started, span => span.Source.Name == McpTelemetry.ActivitySourceName
            && span.TraceId == request.TraceId);
    }

    [Fact]
    public async Task A_client_with_a_trace_of_its_own_is_linked_and_the_use_case_stays_in_ours()
    {
        using var spans = new Spans();
        await using var app = await StartAsync();
        await using var client = await app.ConnectAsync(WatchedModule.Use);

        // The client of the SDK sends its trace along.
        var answer = await CallAsync(client, []);

        var trace = UsingToolsWithPermissions.TextOf(answer).Split(' ')[1];
        Assert.Contains(spans.Started, span => span.Source.Name == "Microsoft.AspNetCore" && IsIn(span, trace));
        var ours = Assert.Single(spans.Started, span => span.Source.Name == McpTelemetry.ActivitySourceName
            && IsIn(span, trace));
        var link = Assert.Single(ours.Links).Context;
        Assert.Contains(spans.Started, span => IsCall(span) && span.SpanId == link.SpanId);
    }

    private static bool IsCall(Activity span) =>
        span.Source.Name == McpTelemetry.SdkName && span.DisplayName == "tools/call look";

    private static bool IsIn(Activity span, string trace) => span.TraceId.ToHexString() == trace;

    private static ValueTask<CallToolResult> CallAsync(McpClient client, JsonObject meta) => client.CallToolAsync(
        new CallToolRequestParams { Name = "look", Meta = meta },
        Cancel);

    private static Task<TestApp> StartAsync() => TestApp.StartAsync(
        app => app.MapModeratoMcp("/mcp", mcp => mcp.AddModule<WatchedModule>()),
        builder => builder.AddModule<WatchedModule>());

    private sealed class Measured : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly ConcurrentQueue<Point> _points = new();

        public Measured(IMeterFactory meters)
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == McpTelemetry.MeterName && instrument.Meter.Scope == meters)
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
            _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
            _listener.Start();
        }

        public IReadOnlyList<Point> Of(string instrument) =>
            [.. _points.Where(point => point.Instrument == instrument)];

        public void Dispose() => _listener.Dispose();

        private void Add(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            var named = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value as string);
            _points.Enqueue(new Point(
                instrument.Name,
                value,
                named[McpTelemetry.ToolTag],
                named[McpTelemetry.ApplicationTag],
                named[McpTelemetry.OutcomeTag]));
        }
    }

    private sealed record Point(
        string Instrument,
        double Value,
        string? Tool,
        string? Application,
        string? Outcome
    );

    private sealed class Spans : IDisposable
    {
        private readonly ActivityListener _listener;

        public Spans()
        {
            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name
                    is McpTelemetry.SdkName or McpTelemetry.ActivitySourceName or "Microsoft.AspNetCore",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                    ActivitySamplingResult.AllDataAndRecorded,
                ActivityStarted = Started.Enqueue,
            };
            ActivitySource.AddActivityListener(_listener);
        }

        public ConcurrentQueue<Activity> Started { get; } = new();

        public void Dispose() => _listener.Dispose();
    }

    private sealed class WatchedModule : IModule, IModuleWithMcp
    {
        public const string Use = "watched.use";
        public const string Hidden = "watched.hidden";

        public string Name => "watched";

        public void Install(IServiceCollection services, IConfiguration configuration) =>
            services.AddPermissions(Use, Hidden);

        public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<WatchedTools>();
    }

    private sealed class UnauditedModule : IModule, IModuleWithMcp
    {
        public string Name => "unaudited";

        public void Install(IServiceCollection services, IConfiguration configuration) =>
            services.AddPermissions(WatchedModule.Use, WatchedModule.Hidden);

        public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<WatchedTools>();
    }

    [McpServerToolType]
    private sealed class WatchedTools(IAuditScopeFactory scopes)
    {
        [McpServerTool]
        [Authorize(Policy = WatchedModule.Use)]
        public string Look() => $"{scopes.Current?.Key} {Activity.Current?.TraceId.ToHexString()}";

        [McpServerTool]
        [Authorize(Policy = WatchedModule.Use)]
        public static string Break() => throw new InvalidOperationException("broken");

        [McpServerTool]
        [Authorize(Policy = WatchedModule.Hidden)]
        public static string Hidden() => "hidden";
    }
}
