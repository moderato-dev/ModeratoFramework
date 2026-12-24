using System.Globalization;
using System.Threading.RateLimiting;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.Buffering;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.Jobs;
using Moderato.Messaging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Moderato.ServiceDefaults;

/// <summary>
/// The one call a Moderato host makes: telemetry, log buffering, health checks, limits and a validated container.
/// </summary>
public static class ModeratoServiceDefaultsExtensions
{
    private const string OtlpEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";
    // FilesTelemetry.MeterName, without a reference to that opt-in package.
    private const string FilesMeterName = "Moderato.Files";
    private const string AppInsightsConnectionString = "APPLICATIONINSIGHTS_CONNECTION_STRING";
    private static readonly string[] HealthPathPrefix = ["/health"];

    /// <summary>Registers container validation, OpenTelemetry, per-request log buffering, health checks, request
    /// timeouts, CORS, rate limits, the shutdown timeout and the app version header. Configuration overrides
    /// <paramref name="configure"/>.</summary>
    public static TBuilder AddModeratoServiceDefaults<TBuilder>(
        this TBuilder builder,
        Action<ModeratoServiceDefaultsOptions>? configure = null)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Settings are needed now (what to register), and again through IOptions (what to run with): same sources, same
        // order.
        var settings = new ModeratoServiceDefaultsOptions();
        configure?.Invoke(settings);
        builder.Configuration.GetSection(ModeratoServiceDefaultsOptions.SectionName).Bind(settings);
        var validation = ModeratoServiceDefaultsOptionsValidator.Check(settings);
        if (validation.Failed)
            throw new OptionsValidationException(
                Options.DefaultName,
                typeof(ModeratoServiceDefaultsOptions),
                validation.Failures);

        settings.ServiceVersion ??= ModeratoAppVersion.OfEntryAssembly();
        var services = builder.Services;
        services.AddOptions<ModeratoServiceDefaultsOptions>()
            .Configure(options => configure?.Invoke(options))
            .BindConfiguration(ModeratoServiceDefaultsOptions.SectionName)
            .PostConfigure(options => options.ServiceVersion ??= settings.ServiceVersion)
            .ValidateOnStart();
        services.AddSingleton<
            IValidateOptions<ModeratoServiceDefaultsOptions>,
            ModeratoServiceDefaultsOptionsValidator>();

        builder.ConfigureContainer(
            new DefaultServiceProviderFactory(
                new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }));
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<HostOptions>(host => host.ShutdownTimeout = settings.Limits.ShutdownTimeout);

        AddTelemetry(builder, settings);
        AddLogBuffering(builder, settings);
        AddHealthChecks(services);
        AddRequestLimits(services, settings);
        AddCors(services, settings);
        AddRateLimiting(services, settings);
        AddOptInPackageCheck(services);
        return builder;
    }

    /// <summary>Adds the middleware of the defaults, in this order: log-buffer flush, security headers, app version
    /// header, CORS, rate limiter, request timeout, body size limit. Call it first (after <c>UseExceptionHandler</c> if
    /// the exception handler should see the buffered logs flushed, before it otherwise), before authentication; see
    /// <c>Moderato.ServiceDefaults</c> for the full host order.</summary>
    public static WebApplication UseModeratoServiceDefaults(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var settings = app.Services.GetRequiredService<IOptions<ModeratoServiceDefaultsOptions>>().Value;

        if (settings.LogBuffering.IsEnabled)
            app.UseMiddleware<LogBufferFlushMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        if (!string.IsNullOrWhiteSpace(settings.ServiceVersion))
            app.UseMiddleware<AppVersionHeaderMiddleware>(settings.ServiceVersion);
        if (settings.Cors.AllowedOrigins.Length > 0)
            app.UseCors(ModeratoPolicies.Cors);
        if (settings.RateLimiting.IsEnabled)
            app.UseRateLimiter();
        app.UseRequestTimeouts();
        app.UseMiddleware<RequestBodyLimitMiddleware>();
        return app;
    }

    /// <summary>Maps <c>/health/live</c> (process is up, runs no checks) and <c>/health/ready</c> (checks tagged
    /// <see cref="ModeratoHealth.ReadyTag"/>). The body is only <c>Healthy</c>, <c>Degraded</c> or <c>Unhealthy</c>:
    /// details (names, descriptions, exceptions) are never exposed; they are logged by the health check publisher of
    /// the host. Anonymous, never rate limited.</summary>
    public static IEndpointRouteBuilder MapModeratoHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapHealthChecks(ModeratoHealth.LivePath, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous().DisableRateLimiting().DisableRequestTimeout();
        endpoints.MapHealthChecks(
            ModeratoHealth.ReadyPath,
            new HealthCheckOptions { Predicate = check => check.Tags.Contains(ModeratoHealth.ReadyTag) })
            .AllowAnonymous().DisableRateLimiting().DisableRequestTimeout();
        return endpoints;
    }

    private static void AddOptInPackageCheck(IServiceCollection services)
    {
        services.TryAddSingleton(_ => new OptInPackages(OptInPackages.FrameworkAssembliesInTheApp()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, OptInPackageCheck>(
            provider => new OptInPackageCheck(
                services,
                provider.GetRequiredService<OptInPackages>(),
                provider.GetRequiredService<ILogger<OptInPackageCheck>>())));
    }

    private static void AddTelemetry(IHostApplicationBuilder builder, ModeratoServiceDefaultsOptions settings)
    {
        var serviceName = settings.ServiceName ?? builder.Configuration[
            "OTEL_SERVICE_NAME"] ?? builder.Environment.ApplicationName;

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName, serviceVersion: settings.ServiceVersion))
            .WithTracing(tracing => tracing
                .AddSource(
                    ContextTelemetry.ActivitySourceName,
                    MessagingTelemetry.ActivitySourceName,
                    JobsTelemetry.ActivitySourceName)
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => !context.Request.Path.StartsWithSegments(
                        HealthPathPrefix[0],
                        StringComparison.OrdinalIgnoreCase))
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(MessagingTelemetry.MeterName, JobsTelemetry.MeterName, FilesMeterName)
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointVariable]))
            telemetry.UseOtlpExporter();

        var azureConnectionString = builder.Configuration[AppInsightsConnectionString];
        if (!string.IsNullOrWhiteSpace(azureConnectionString))
            telemetry.UseAzureMonitor(options => options.ConnectionString = azureConnectionString);
    }

    private static void AddLogBuffering(IHostApplicationBuilder builder, ModeratoServiceDefaultsOptions settings)
    {
        if (!settings.LogBuffering.IsEnabled)
            return;

        // Buffered levels must pass the category filter to reach the buffer; an app that configures its levels keeps
        // its choice. Framework categories stay at Information: their Trace output would fill every request's buffer.
        if (builder.Configuration["Logging:LogLevel:Default"] is null)
        {
            builder.Logging.SetMinimumLevel(LogLevel.Trace);
            builder.Logging.AddFilter("Microsoft", LogLevel.Information);
            builder.Logging.AddFilter("System", LogLevel.Information);
        }

        var rule = new LogBufferingFilterRule(logLevel: settings.LogBuffering.BufferedLevel);
        builder.Logging.AddPerIncomingRequestBuffer(options =>
        {
            options.MaxPerRequestBufferSizeInBytes = settings.LogBuffering.MaxBufferSizeInBytes;
            options.Rules.Add(rule);
        });
        // Work outside a request (jobs, relays): Trace/Debug are dropped instead of written; warnings and errors are
        // never buffered.
        builder.Logging.AddGlobalBuffer(options => options.Rules.Add(rule));
        builder.Services.Replace(ServiceDescriptor.Singleton<LogBuffer>(
            services => new RequestEndLogBuffer(
                services.GetRequiredService<PerRequestLogBuffer>(),
                services.GetRequiredService<GlobalLogBuffer>())));
    }

    private static void AddHealthChecks(IServiceCollection services) => services.AddHealthChecks();

    private static void AddRequestLimits(IServiceCollection services, ModeratoServiceDefaultsOptions settings) =>
        services.AddRequestTimeouts(options =>
        {
            options.DefaultPolicy = new RequestTimeoutPolicy
            {
                Timeout = settings.Limits.RequestTimeout,
                TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
                WriteTimeoutResponse = WriteTimeoutProblem,
            };
            options.AddPolicy(ModeratoPolicies.LongRequestTimeout, new RequestTimeoutPolicy
            {
                Timeout = settings.Limits.LongRequestTimeout,
                TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
                WriteTimeoutResponse = WriteTimeoutProblem,
            });
        });

    private static Task WriteTimeoutProblem(HttpContext context) =>
        LimitProblems.WriteAsync(context, StatusCodes.Status504GatewayTimeout).AsTask();

    private static void AddCors(IServiceCollection services, ModeratoServiceDefaultsOptions settings)
    {
        var cors = settings.Cors;
        if (cors.AllowedOrigins.Length == 0)
            return;

        services.AddCors(options => options.AddPolicy(ModeratoPolicies.Cors, (CorsPolicyBuilder policy) => policy
            .WithOrigins(cors.AllowedOrigins)
            .WithMethods(cors.AllowedMethods)
            .WithHeaders(cors.AllowedHeaders)
            .WithExposedHeaders(cors.ExposedHeaders)));
    }

    private static void AddRateLimiting(IServiceCollection services, ModeratoServiceDefaultsOptions settings)
    {
        if (!settings.RateLimiting.IsEnabled)
            return;

        var limits = settings.RateLimiting;
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(
                        retryAfter.TotalSeconds)).ToString(
                        CultureInfo.InvariantCulture);
                return LimitProblems.WriteAsync(context.HttpContext, StatusCodes.Status429TooManyRequests);
            };
            // Only endpoints count: a request that matches none (the built frontend's files, its client-side routes) is
            // cheap, and one page load fetches many of them before sign-in, on the IP's budget (#304).
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Request.Path.StartsWithSegments(HealthPathPrefix[0], StringComparison.OrdinalIgnoreCase)
                    ? RateLimitPartition.GetNoLimiter("health")
                    : context.GetEndpoint() is null
                    ? RateLimitPartition.GetNoLimiter("no-endpoint")
                    : RateLimitPartition.GetFixedWindowLimiter(
                        "all:" + Caller(context),
                        _ => FixedWindow(limits.PermitLimit, limits.Window)));
            options.AddPolicy(ModeratoPolicies.StrictRateLimit, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "strict:" + Caller(context),
                    _ => FixedWindow(limits.StrictPermitLimit, limits.StrictWindow)));
        });
    }

    private static FixedWindowRateLimiterOptions FixedWindow(int permits, TimeSpan window) =>
        new() { PermitLimit = permits, Window = window, QueueLimit = 0, AutoReplenishment = true };

    private static string Caller(HttpContext context) =>
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? context.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";
}
