using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Moderato.Http;

/// <summary>Registration of outbound HTTP clients for integration adapters (ADR-0021).</summary>
public static class ModeratoHttpServiceCollectionExtensions
{
    /// <summary>
    /// Adds the typed client of an adapter that implements a domain port, with the standard outbound behaviour:
    /// total and attempt timeouts, retry with exponential backoff and jitter only for idempotent methods or calls with
    /// an <c>Idempotency-Key</c>, a circuit breaker, validated settings (<see cref="ModeratoHttpClientOptions"/> from
    /// <c>Moderato:Http:Clients:{name}</c>), no context or baggage to third parties, and only W3C trace headers sent.
    /// Add authentication on the result (<see cref="ModeratoHttpClientBuilderExtensions"/>).
    /// </summary>
    /// <typeparam name="TClient">The adapter class; takes an <see cref="HttpClient"/> in its constructor.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="name">The client name: the configuration key and the name in logs and metrics.</param>
    /// <param name="configure">Code defaults; configuration overrides them.</param>
    public static IHttpClientBuilder AddModeratoHttpClient<TClient>(
        this IServiceCollection services, string name, Action<ModeratoHttpClientOptions>? configure = null)
        where TClient : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var options = services.AddOptions<ModeratoHttpClientOptions>(name);
        if (configure is not null)
            options.Configure(configure);
        options.BindConfiguration($"{ModeratoHttpClientOptions.SectionName}:{name}").ValidateOnStart();
        services.AddSingleton<IValidateOptions<ModeratoHttpClientOptions>>(provider =>
            new ModeratoHttpClientOptionsValidator(provider.GetRequiredService<IHostEnvironment>(), name));

        var client = services.AddHttpClient<TClient>(name);
        client.ConfigureHttpClient((provider, http) =>
        {
            http.BaseAddress = provider.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>().Get(
                name).BaseAddress;
            http.Timeout = Timeout.InfiniteTimeSpan; // the pipeline's total timeout governs
        });
        client.ConfigurePrimaryHttpMessageHandler(provider => CreatePrimaryHandler(provider, name));

        // Outermost first: failures, then one idempotency key per call, then retries; the context policy is nearest the
        // network.
        client.AddHttpMessageHandler(_ => new FailureTranslationHandler(name));
        client.AddHttpMessageHandler(
            provider => new IdempotencyKeyHandler(
                name,
                provider.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>()));
        client.AddStandardResilienceHandler().Configure((resilience, provider) =>
            ConfigureResilience(
                resilience,
                provider.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>().Get(name)));
        client.AddHttpMessageHandler(
            provider => new ContextPolicyHandler(
                name,
                provider.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>()));
        return client;
    }

    private static SocketsHttpHandler CreatePrimaryHandler(IServiceProvider provider, string name)
    {
        var settings = provider.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>().Get(name);
        return new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2), // follow DNS changes
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
                | DecompressionMethods.Brotli,
            // Third parties get traceparent/tracestate; baggage only for internal services. The built-in diagnostics
            // handler sits below every DelegatingHandler.
            ActivityHeadersPropagator = settings.IsContextPropagated ? null : new TraceOnlyPropagator(),
        };
    }

    private static void ConfigureResilience(
        HttpStandardResilienceOptions resilience,
        ModeratoHttpClientOptions settings)
    {
        resilience.TotalRequestTimeout.Timeout = settings.TotalTimeout;
        resilience.AttemptTimeout.Timeout = settings.AttemptTimeout;

        // The standard options need at least one retry; zero retries = never handle.
        resilience.Retry.MaxRetryAttempts = Math.Max(1, settings.MaxRetryAttempts);
        resilience.Retry.Delay = settings.RetryDelay;
        resilience.Retry.BackoffType = DelayBackoffType.Exponential;
        resilience.Retry.UseJitter = true;
        // Transient failure AND the call can be repeated without a second effect (idempotent method or
        // Idempotency-Key).
        resilience.Retry.ShouldHandle = arguments =>
        {
            var request = arguments.Context.GetRequestMessage();
            var isRepeatable = request is not null && request.IsRepeatable();
            var isEnabled = settings.MaxRetryAttempts > 0;
            return ValueTask.FromResult(
                isEnabled && isRepeatable && HttpClientResiliencePredicates.IsTransient(arguments.Outcome));
        };

        resilience.CircuitBreaker.FailureRatio = settings.CircuitBreakerFailureRatio;
        resilience.CircuitBreaker.MinimumThroughput = settings.CircuitBreakerMinimumThroughput;
        resilience.CircuitBreaker.SamplingDuration = settings.CircuitBreakerSamplingDuration;
        resilience.CircuitBreaker.BreakDuration = settings.CircuitBreakerBreakDuration;
    }
}
