using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Jobs;

/// <summary>Runs attempts and recurring occurrences for the adapter; owns the retry policy.</summary>
internal sealed class JobExecutor(
    JobRegistry registry,
    JobSerializer serializer,
    IServiceScopeFactory scopes,
    IJobBackend backend,
    JobsRuntimeOptions options,
    JobsMetrics metrics,
    TimeProvider time,
    ILogger logger) : IJobExecutor
{
    private static readonly ActivitySource Source = new(JobsTelemetry.ActivitySourceName);

    public async Task<JobOutcome> ExecuteAsync(JobEnvelope envelope, string jobId, int attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentException.ThrowIfNullOrEmpty(jobId);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);

        if (!registry.TryGetByName(envelope.Name, out var registration))
        {
            JobsLog.UnknownJob(logger, envelope.Name, jobId);
            return Finish(envelope.Name, JobOutcome.Dead($"No job is registered with the name '{envelope.Name}'."), hasFailed: false, TimeSpan.Zero);
        }

        JobInvocation invocation;
        try
        {
            invocation = registration.Prepare(serializer, envelope.ArgsJson);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return Unreadable(envelope, jobId, exception);
        }

        await using var scope = scopes.CreateAsyncScope();
        IDisposable restored;
        try
        {
            restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(envelope.Context, scope.ServiceProvider);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return Unreadable(envelope, jobId, exception);
        }

        using (restored)
        {
            using var activity = StartActivity(envelope, jobId, attempt);
            var started = time.GetTimestamp();
            var context = new JobContext(jobId, envelope.Name, attempt, envelope.ScheduledFor);
            var (outcome, failure) = await RunAsync(invocation, scope.ServiceProvider, context, registration, cancellationToken);
            if (activity is not null)
            {
                activity.SetTag(JobsTelemetry.OutcomeTag, JobsMetrics.OutcomeName(outcome.Kind));
                if (failure is not null)
                {
                    activity.SetStatus(ActivityStatusCode.Error, outcome.Error);
                    activity.AddException(failure);
                }
            }

            return Finish(envelope.Name, outcome, hasFailed: failure is not null, time.GetElapsedTime(started));
        }
    }

    public async Task TriggerRecurringAsync(RecurringJobDefinition definition, DateTimeOffset occurrence, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);

        using var activity = Source.StartActivity(JobsTelemetry.TriggerActivityName, ActivityKind.Internal);
        activity?.SetTag(JobsTelemetry.RecurringIdTag, definition.Id);
        activity?.SetTag(JobsTelemetry.JobNameTag, definition.JobName);
        if (!registry.TryGetByName(definition.JobName, out _))
        {
            JobsLog.OccurrenceOfUnknownJob(logger, definition.Id, definition.JobName);
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
        if (definition.Scope != RecurringScope.PerTenant)
        {
            await backend.EnqueueAsync(
                new JobEnvelope(definition.JobName, definition.ArgsJson, context, occurrence),
                runAt: null,
                DeduplicationKeys.ForRecurring(null, definition.Id),
                cancellationToken);
            return;
        }

        foreach (var tenant in await scope.ServiceProvider.GetRequiredService<ITenantCatalog>().GetAllAsync(cancellationToken))
        {
            var tenantContext = new Dictionary<string, string>(context, StringComparer.Ordinal) { [ContextHeaders.TenantId] = tenant.Id.Value };
            await EnqueueForTenantAsync(definition, tenant.Id, new JobEnvelope(definition.JobName, definition.ArgsJson, tenantContext, occurrence), cancellationToken);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One tenant's failure must not stop the others; it is logged.")]
    private async Task EnqueueForTenantAsync(RecurringJobDefinition definition, TenantId tenant, JobEnvelope envelope, CancellationToken cancellationToken)
    {
        try
        {
            await backend.EnqueueAsync(envelope, runAt: null, DeduplicationKeys.ForRecurring(tenant, definition.Id), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            JobsLog.OccurrenceFailed(logger, exception, definition.Id, tenant.Value);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Any failure of a job is an outcome for the adapter, never an exception.")]
    private async Task<(JobOutcome Outcome, Exception? Failure)> RunAsync(
        JobInvocation invocation, IServiceProvider scope, JobContext context, JobRegistration registration, CancellationToken cancellationToken)
    {
        try
        {
            await invocation(scope, context, cancellationToken);
            JobsLog.Succeeded(logger, context.Name, context.JobId, context.Attempt);
            return (JobOutcome.Succeeded, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            JobsLog.Interrupted(logger, context.Name, context.JobId, context.Attempt);
            return (JobOutcome.Interrupted, null);
        }
        catch (PermanentJobFailureException exception)
        {
            JobsLog.Dead(logger, exception, context.Name, context.JobId, context.Attempt);
            return (JobOutcome.Dead(exception.Message), exception);
        }
        catch (Exception exception)
        {
            var policy = registration.RetryPolicy ?? options.DefaultRetryPolicy;
            var error = $"{exception.GetType().FullName}: {exception.Message}";
            if (context.Attempt >= policy.MaxAttempts)
            {
                JobsLog.Dead(logger, exception, context.Name, context.JobId, context.Attempt);
                return (JobOutcome.Dead(error), exception);
            }

            var delay = policy.GetRetryDelay(context.Attempt, options.RandomSource());
            JobsLog.Retrying(logger, exception, context.Name, context.JobId, context.Attempt, delay);
            return (JobOutcome.Retry(delay, error), exception);
        }
    }

    private static Activity? StartActivity(JobEnvelope envelope, string jobId, int attempt)
    {
        // The context restore continues the captured trace only when Moderato.Context is sampled; otherwise continue it here.
        var parent = default(ActivityContext);
        if (Activity.Current?.Source.Name != ContextTelemetry.ActivitySourceName
            && envelope.Context.TryGetValue(ContextHeaders.TraceParent, out var traceParent))
        {
            envelope.Context.TryGetValue(ContextHeaders.TraceState, out var traceState);
            _ = ActivityContext.TryParse(traceParent, traceState, isRemote: true, out parent);
        }

        var activity = parent == default
            ? Source.StartActivity(JobsTelemetry.ExecuteActivityName, ActivityKind.Consumer)
            : Source.StartActivity(JobsTelemetry.ExecuteActivityName, ActivityKind.Consumer, parent);
        activity?.SetTag(JobsTelemetry.JobNameTag, envelope.Name);
        activity?.SetTag(JobsTelemetry.JobIdTag, jobId);
        activity?.SetTag(JobsTelemetry.AttemptTag, attempt);
        return activity;
    }

    private JobOutcome Unreadable(JobEnvelope envelope, string jobId, Exception exception)
    {
        JobsLog.Unreadable(logger, exception, envelope.Name, jobId);
        return Finish(envelope.Name, JobOutcome.Dead($"{exception.GetType().FullName}: {exception.Message}"), hasFailed: true, TimeSpan.Zero);
    }

    private JobOutcome Finish(string jobName, JobOutcome outcome, bool hasFailed, TimeSpan duration)
    {
        metrics.Record(jobName, outcome, hasFailed, duration);
        return outcome;
    }
}
