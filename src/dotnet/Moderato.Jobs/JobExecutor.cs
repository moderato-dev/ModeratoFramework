using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Jobs;

internal sealed class JobExecutor(
    JobRegistry registry,
    JobSerializer serializer,
    IServiceScopeFactory scopes,
    IJobBackend backend,
    JobsRuntimeOptions options,
    JobsMetrics metrics,
    TimeProvider time,
    ILogger logger
) : IJobExecutor
{
    private static readonly ActivitySource Source = new(JobsTelemetry.ActivitySourceName);

    public async Task<JobAttemptOutcome> ExecuteAsync(
        JobEnvelope envelope,
        string jobId,
        int attempt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentException.ThrowIfNullOrEmpty(jobId);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);

        if (!registry.TryGetByName(envelope.Name, out var registration))
        {
            JobsLog.UnknownJob(logger, envelope.Name, jobId);
            return Finish(
                envelope.Name,
                JobAttemptOutcome.Dead($"No job is registered with the name '{envelope.Name}'."),
                hasFailed: false,
                TimeSpan.Zero);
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
        if (await WaitAsync(envelope, jobId, scope.ServiceProvider, cancellationToken) is { } wait)
            return Finish(envelope.Name, wait, hasFailed: false, TimeSpan.Zero);

        IDisposable restored;
        try
        {
            restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(
                envelope.Context,
                scope.ServiceProvider);
            // With the rights of the job itself: those of the user who started it may have changed since.
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(
                SystemActors.Job(envelope.Name));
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
            var (outcome, failure) = await RunAsync(
                invocation,
                scope.ServiceProvider,
                context,
                registration,
                cancellationToken);
            var hasFailed = outcome.Kind is JobAttemptOutcomeKind.Retry or JobAttemptOutcomeKind.Dead;
            if (activity is not null)
            {
                activity.SetTag(JobsTelemetry.OutcomeTag, JobsMetrics.OutcomeName(outcome.Kind));
                if (hasFailed)
                {
                    activity.SetStatus(ActivityStatusCode.Error, outcome.Error);
                }

                if (failure is not null)
                {
                    activity.AddException(failure);
                }
            }

            return Finish(envelope.Name, outcome, hasFailed, time.GetElapsedTime(started));
        }
    }

    public async Task TriggerRecurringAsync(
        RecurringJobDefinition definition,
        DateTimeOffset occurrence,
        CancellationToken cancellationToken)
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
        var context = new Dictionary<string, string>(
            scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture(),
            StringComparer.Ordinal);
        if (definition.TriggeredByUserId is { } userId)
            context[ContextHeaders.TriggeredByUserId] = userId;
        if (definition.Scope != RecurringScope.PerTenant)
        {
            await backend.EnqueueAsync(
                new JobEnvelope(definition.JobName, definition.ArgsJson, context, occurrence),
                runAt: null,
                DeduplicationKeys.ForRecurring(null, definition.Id),
                cancellationToken);
            return;
        }

        foreach (var tenant in await scope.ServiceProvider.GetRequiredService<ITenantCatalog>().GetAllAsync(
            cancellationToken))
        {
            var tenantContext = new Dictionary<string, string>(context, StringComparer.Ordinal)
            {
                [ContextHeaders.TenantId] = tenant.Id.ToString()
            };
            await EnqueueForTenantAsync(
                definition,
                tenant,
                new JobEnvelope(definition.JobName, definition.ArgsJson, tenantContext, occurrence),
                cancellationToken);
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A check that fails (the tenant catalog's database is away) makes the job wait, never fail.")]
    private async Task<JobAttemptOutcome?> WaitAsync(
        JobEnvelope envelope,
        string jobId,
        IServiceProvider scope,
        CancellationToken cancellationToken)
    {
        try
        {
            if (await scope.AreContextGatesOpenAsync(envelope.Context, cancellationToken))
                return null;

            JobsLog.Postponed(logger, envelope.Name, jobId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return JobAttemptOutcome.Interrupted;
        }
        catch (Exception exception)
        {
            JobsLog.GateFailed(logger, exception, envelope.Name, jobId);
        }

        return JobAttemptOutcome.Postponed(ContextGates.RecheckDelay);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One tenant's failure must not stop the others; it is logged.")]
    private async Task EnqueueForTenantAsync(
        RecurringJobDefinition definition,
        TenantInfo tenant,
        JobEnvelope envelope,
        CancellationToken cancellationToken)
    {
        try
        {
            await backend.EnqueueAsync(
                envelope,
                runAt: null,
                DeduplicationKeys.ForRecurring(tenant.Id, definition.Id),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            JobsLog.OccurrenceFailed(logger, exception, definition.Id, tenant.Slug.Value, tenant.Id.Value);
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Any failure of a job is an outcome for the adapter, never an exception.")]
    private async Task<(JobAttemptOutcome Outcome, Exception? Failure)> RunAsync(
        JobInvocation invocation,
        IServiceProvider scope,
        JobContext context,
        JobRegistration registration,
        CancellationToken cancellationToken)
    {
        JobOutcome outcome;
        try
        {
            outcome = await invocation(scope, context, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            JobsLog.Interrupted(logger, context.Name, context.JobId, context.Attempt);
            return (JobAttemptOutcome.Interrupted, null);
        }
        catch (Exception exception)
        {
            var error = $"{exception.GetType().FullName}: {exception.Message}";
            if (context.Attempt >= PolicyOf(registration).MaxAttempts)
            {
                JobsLog.Dead(logger, exception, context.Name, context.JobId, context.Attempt);
                return (JobAttemptOutcome.Dead(error), exception);
            }

            var delay = RetryDelay(registration, context.Attempt);
            JobsLog.Retrying(logger, exception, context.Name, context.JobId, context.Attempt, delay);
            return (JobAttemptOutcome.Retry(delay, error), exception);
        }

        return (Carry(outcome, context, registration), null);
    }

    private JobAttemptOutcome Carry(JobOutcome outcome, JobContext context, JobRegistration registration)
    {
        if (outcome.Kind == JobOutcomeKind.Succeeded)
        {
            JobsLog.Succeeded(logger, context.Name, context.JobId, context.Attempt);
            return JobAttemptOutcome.Succeeded;
        }

        var error = outcome.Error is { } domainError
            ? $"{domainError.Code}: {domainError}"
            : $"{context.Name} returned no outcome (default(JobOutcome)); return JobOutcome.Succeeded, Retry or "
                + "Reject.";
        if (outcome.Kind == JobOutcomeKind.Rejected || context.Attempt >= PolicyOf(registration).MaxAttempts)
        {
            JobsLog.DeadByOutcome(logger, context.Name, context.JobId, context.Attempt, outcome.ToString());
            return JobAttemptOutcome.Dead(error);
        }

        var delay = RetryDelay(registration, context.Attempt);
        JobsLog.RetryRequested(logger, context.Name, context.JobId, context.Attempt, outcome.ToString(), delay);
        return JobAttemptOutcome.Retry(delay, error);
    }

    private JobRetryPolicy PolicyOf(JobRegistration registration) =>
        registration.RetryPolicy ?? options.DefaultRetryPolicy;

    private TimeSpan RetryDelay(JobRegistration registration, int attempt) =>
        PolicyOf(registration).GetRetryDelay(attempt, options.RandomSource());

    private static Activity? StartActivity(JobEnvelope envelope, string jobId, int attempt)
    {
        // The context restore continues the captured trace only when Moderato.Context is sampled; otherwise continue it
        // here.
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

    private JobAttemptOutcome Unreadable(JobEnvelope envelope, string jobId, Exception exception)
    {
        JobsLog.Unreadable(logger, exception, envelope.Name, jobId);
        return Finish(
            envelope.Name,
            JobAttemptOutcome.Dead($"{exception.GetType().FullName}: {exception.Message}"),
            hasFailed: true,
            TimeSpan.Zero);
    }

    private JobAttemptOutcome Finish(string jobName, JobAttemptOutcome outcome, bool hasFailed, TimeSpan duration)
    {
        metrics.Record(jobName, outcome, hasFailed, duration);
        return outcome;
    }
}
