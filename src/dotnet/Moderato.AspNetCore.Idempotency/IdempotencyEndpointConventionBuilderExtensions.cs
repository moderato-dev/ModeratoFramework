using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Endpoints;
using Moderato.Idempotency.Abstractions;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>Marks create endpoints as idempotent and picks a module's store.</summary>
public static class IdempotencyEndpointConventionBuilderExtensions
{
    private static readonly ResponseHeaderMetadata ReplayedHeader = new(
        IdempotencyHeaders.Replayed,
        "true when the response is the stored response of an earlier request with the same Idempotency-Key.");

    private static readonly ResponseHeaderMetadata RetryAfterHeader = new(
        "Retry-After",
        "Seconds to wait before retrying: the first request with this Idempotency-Key is still running.",
        StatusCodes.Status409Conflict);

    /// <summary>Requires <c>Idempotency-Key</c> (ADR-0021): a repeated request gets the stored response, a wrong one
    /// 400, 409 or 422 (<see cref="IdempotencyProblemCodes"/>). Throws without
    /// <see cref="IdempotencyApplicationBuilderExtensions.UseModeratoIdempotency"/> in the pipeline.</summary>
    /// <param name="builder">The endpoint builder.</param>
    public static RouteHandlerBuilder RequireIdempotencyKey(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.WithMetadata(IdempotencyKeyMetadata.Instance, ReplayedHeader, RetryAfterHeader)
            .AddEndpointFilter(static (context, next) => context.HttpContext.Items.ContainsKey(
                IdempotencyMiddleware.Marker)
                ? next(context)
                : throw new InvalidOperationException(
                    "The endpoint requires an Idempotency-Key, but the idempotency middleware did not run: add "
                    + "app.UseModeratoIdempotency() after UseAuthorization()."));
        return builder
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    /// <summary>Uses the keyed <see cref="IIdempotencyStore"/> <paramref name="serviceKey"/> for these endpoints.
    /// Rarely needed: an endpoint mapped by <c>MapModules</c> already uses the store of its module.</summary>
    /// <typeparam name="TBuilder">An endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <param name="serviceKey">The DI key the module registered its store with, e.g. its module name.</param>
    public static TBuilder WithIdempotencyStore<TBuilder>(this TBuilder builder, object serviceKey)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(new IdempotencyStoreMetadata(serviceKey));
    }
}
