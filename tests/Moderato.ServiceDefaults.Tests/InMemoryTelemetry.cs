using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Moderato.ServiceDefaults.Tests;

/// <summary>
/// The in-memory exporter of the tests: what the OpenTelemetry pipeline of the host would send, kept in lists.
/// </summary>
internal sealed class InMemoryTelemetry
{
    private readonly List<(string Source, string Name)> _spans = [];
    private readonly List<(string Meter, string Name)> _metrics = [];

    public IReadOnlyList<(string Source, string Name)> Spans
    {
        get
        {
            lock (_spans)
                return [.. _spans];
        }
    }

    public IReadOnlyList<(string Meter, string Name)> Metrics
    {
        get
        {
            lock (_metrics)
                return [.. _metrics];
        }
    }

    /// <summary>
    /// The server span ends after the response reached the client: yield until it was exported (bounded, no sleeping).
    /// </summary>
    public async Task WaitForSpanAsync(string name)
    {
        var watch = Stopwatch.StartNew();
        while (!Spans.Any(span => span.Name == name) && watch.Elapsed < TimeSpan.FromSeconds(10))
            await Task.Yield();
    }

    public void AddTo(IServiceCollection services)
    {
        services.ConfigureOpenTelemetryTracerProvider((_, tracing) =>
            tracing.AddProcessor(new SimpleActivityExportProcessor(new Collector<Activity>(activity =>
            {
                lock (_spans)
                    _spans.Add((activity.Source.Name, activity.DisplayName));
            }))));
        services.ConfigureOpenTelemetryMeterProvider((_, metrics) =>
            metrics.AddReader(new BaseExportingMetricReader(new Collector<Metric>(metric =>
            {
                lock (_metrics)
                    _metrics.Add((metric.MeterName, metric.Name));
            }))));
    }

    private sealed class Collector<T>(
        Action<T> keep
    ) : BaseExporter<T> where T : class
    {
        public override ExportResult Export(in Batch<T> batch)
        {
            foreach (var item in batch)
                keep(item);
            return ExportResult.Success;
        }
    }
}
