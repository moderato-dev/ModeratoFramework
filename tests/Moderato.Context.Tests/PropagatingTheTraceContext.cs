using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class PropagatingTheTraceContext : IDisposable
{
    private const string TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";

    private static readonly ActivitySource Source = new("Moderato.Context.Tests");

    private readonly ActivityListener _listener = new()
    {
        ShouldListenTo = source => source.Name is ContextTelemetry.ActivitySourceName or "Moderato.Context.Tests",
        Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
    };

    private readonly List<IServiceScope> _scopes = [];
    private readonly ServiceProvider _provider;

    public PropagatingTheTraceContext()
    {
        ActivitySource.AddActivityListener(_listener);
        _provider = new ServiceCollection().AddModeratoContext().BuildServiceProvider(validateScopes: true);
        Activity.Current = null;
    }

    public void Dispose()
    {
        _scopes.ForEach(scope => scope.Dispose());
        _provider.Dispose();
        _listener.Dispose();
    }

    private IReadOnlyDictionary<string, string> Capture()
    {
        using var scope = _provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
    }

    private IDisposable Restore(Dictionary<string, string> headers)
    {
        var scope = _provider.CreateScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(headers, scope.ServiceProvider);
    }

    [Fact]
    public void Captures_the_current_activity_as_w3c_traceparent_and_tracestate()
    {
        using var activity = Source.StartActivity("publish")!;
        activity.TraceStateString = "vendor=value";

        var headers = Capture();

        Assert.Equal(activity.Id, headers[ContextHeaders.TraceParent]);
        Assert.Equal("vendor=value", headers[ContextHeaders.TraceState]);
    }

    [Fact]
    public void Captures_no_trace_without_a_current_activity()
    {
        var headers = Capture();

        Assert.False(headers.ContainsKey(ContextHeaders.TraceParent));
        Assert.False(headers.ContainsKey(ContextHeaders.TraceState));
    }

    [Fact]
    public void Restores_the_captured_trace_as_the_remote_parent_of_a_new_activity()
    {
        using var restored = Restore(
            new() { [ContextHeaders.TraceParent] = TraceParent, [ContextHeaders.TraceState] = "vendor=value" });

        var activity = Activity.Current!;
        Assert.Equal(ContextTelemetry.ActivitySourceName, activity.Source.Name);
        Assert.Equal(ContextTelemetry.RestoreActivityName, activity.OperationName);
        Assert.Equal("0af7651916cd43dd8448eb211c80319c", activity.TraceId.ToHexString());
        Assert.Equal("b7ad6b7169203331", activity.ParentSpanId.ToHexString());
        Assert.True(activity.HasRemoteParent);
        Assert.Equal("vendor=value", activity.TraceStateString);
    }

    [Fact]
    public void Ends_the_restored_activity_when_the_restore_is_disposed()
    {
        var restored = Restore(new() { [ContextHeaders.TraceParent] = TraceParent });
        var activity = Activity.Current!;

        restored.Dispose();

        Assert.True(activity.IsStopped);
        Assert.Null(Activity.Current);
    }

    [Fact]
    public void Starts_no_activity_without_a_traceparent()
    {
        using var restored = Restore([]);

        Assert.Null(Activity.Current);
    }

    [Fact]
    public void Starts_no_activity_for_an_invalid_traceparent()
    {
        using var restored = Restore(new() { [ContextHeaders.TraceParent] = "not-a-traceparent" });

        Assert.Null(Activity.Current);
    }
}
