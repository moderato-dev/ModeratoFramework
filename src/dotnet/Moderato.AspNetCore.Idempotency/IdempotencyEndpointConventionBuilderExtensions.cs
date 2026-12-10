using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>Marks create endpoints as idempotent and picks a module's store.</summary>
public static class IdempotencyEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Requires <c>Idempotency-Key</c> (ADR-0021): the middleware (<see cref="IdempotencyApplicationBuilderExtensions.UseModeratoIdempotency"/>)
    /// replays the stored response for a repeated request and answers 400/409/422 (<see cref="IdempotencyProblemCodes"/>).
    /// Adds <see cref="IdempotencyKeyMetadata"/> and the 409/422 problem responses for the OpenAPI document.
    /// </summary>
    /// <param name="builder">The endpoint builder.</param>
    /// <returns>The same builder.</returns>
    /// <remarks>The endpoint throws <see cref="InvalidOperationException"/> when the middleware is not in the pipeline.</remarks>
    public static RouteHandlerBuilder RequireIdempotencyKey(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.WithMetadata(IdempotencyKeyMetadata.Instance)
            .AddEndpointFilter(static (context, next) => context.HttpContext.Items.ContainsKey(IdempotencyMiddleware.Marker)
                ? next(context)
                : throw new InvalidOperationException(
                    "The endpoint requires an Idempotency-Key, but the idempotency middleware did not run: add app.UseModeratoIdempotency() after UseAuthorization()."));
        return builder
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    /// <summary>
    /// Uses the keyed <see cref="IIdempotencyStore"/> <paramref name="serviceKey"/> (the module's database store, so the record
    /// commits with the module's DbContext) for these endpoints; on a module's route group. Without it: the unkeyed store.
    /// </summary>
    /// <typeparam name="TBuilder">An endpoint or group builder.</typeparam>
    /// <param name="builder">The builder.</param>
    /// <param name="serviceKey">The DI key the module registered its store with, e.g. its module name.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder WithIdempotencyStore<TBuilder>(this TBuilder builder, object serviceKey)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(new IdempotencyStoreMetadata(serviceKey));
    }
}
