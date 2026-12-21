using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace Moderato.ServiceDefaults;

/// <summary>Per-endpoint relaxations of the request limits.</summary>
public static class RequestLimitsEndpointExtensions
{
    /// <summary>Allows a larger request body on this endpoint (uploads).</summary>
    public static TBuilder WithMaxRequestBodySize<TBuilder>(
        this TBuilder builder,
        long bytes) where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
        return builder.WithMetadata(new MaxRequestBodySizeMetadata(bytes));
    }

    /// <summary>
    /// Gives this endpoint the long request timeout (<see cref="ModeratoPolicies.LongRequestTimeout"/>).
    /// </summary>
    public static TBuilder WithLongRequestTimeout<TBuilder>(
        this TBuilder builder) where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.WithRequestTimeout(ModeratoPolicies.LongRequestTimeout);
        return builder;
    }
}

/// <summary>Endpoint metadata of <c>WithMaxRequestBodySize</c>.</summary>
internal sealed record MaxRequestBodySizeMetadata(long Bytes);

/// <summary>
/// Rejects a body larger than the limit: with 413 when <c>Content-Length</c> says so, otherwise through the server's
/// body-size feature (Kestrel) while the body is read.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the framework (UseMiddleware).")]
internal sealed class RequestBodyLimitMiddleware(
    RequestDelegate next,
    IOptions<ModeratoServiceDefaultsOptions> options
)
{
    private readonly long _default = options.Value.Limits.MaxRequestBodySize;

    public Task InvokeAsync(HttpContext context)
    {
        var limit = context.GetEndpoint()?.Metadata.GetMetadata<MaxRequestBodySizeMetadata>()?.Bytes ?? _default;
        if (context.Request.ContentLength > limit)
            return LimitProblems.WriteAsync(context, StatusCodes.Status413PayloadTooLarge).AsTask();

        var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = limit;
        return next(context);
    }
}
