using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Authorization;
using Moderato.Notifications.Push;
using Moderato.WebPush;

namespace Moderato.AspNetCore.Notifications;

/// <summary>Maps the endpoints a PWA uses to receive push notifications.</summary>
public static class PushEndpointRouteBuilderExtensions
{
    /// <summary>Maps the key and device endpoints of web push for the signed-in user. Needs <c>AddModeratoWebPush</c>
    /// and <c>AddModeratoNotificationPush</c> with an <c>IPushDeviceStore</c>.</summary>
    /// <param name="app">The routes.</param>
    /// <param name="pattern">The route of the group.</param>
    /// <returns>The group, for more conventions.</returns>
    public static RouteGroupBuilder MapNotificationPush(
        this IEndpointRouteBuilder app, [StringSyntax("Route")] string pattern = "/api/notifications/push")
    {
        ArgumentNullException.ThrowIfNull(app);
        var group = app.MapGroup(pattern);
        group.RequireAuthorization();
        group.MapGet(
                "/key",
                (IOptions<WebPushOptions> options) => TypedResults.Ok(new PushKeyResponse(options.Value.PublicKey)))
            .WithName("GetNotificationPushKey")
            .Produces<PushKeyResponse>();
        group.MapPut(
                "/devices",
                async Task<IResult> (PushDeviceRequest request, HttpContext context) =>
                {
                    if (context.User.FindUserId() is not { } user)
                        return TypedResults.Unauthorized();

                    if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out var endpoint)
                        || endpoint.Scheme != Uri.UriSchemeHttps
                        || string.IsNullOrWhiteSpace(request.P256dh)
                        || string.IsNullOrWhiteSpace(request.Auth))
                        return TypedResults.BadRequest();

                    await context.RequestServices.GetRequiredService<IPushDeviceStore>().AddAsync(
                        new PushDevice(
                            Guid.NewGuid(),
                            user,
                            new WebPushSubscription(request.Endpoint, request.P256dh, request.Auth)),
                        context.RequestAborted);
                    return TypedResults.NoContent();
                })
            .WithName("SavePushDevice")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        return group;
    }
}

/// <summary>The public VAPID key the browser subscribes with.</summary>
/// <param name="PublicKey">The key, base64url.</param>
public sealed record PushKeyResponse(string PublicKey);

/// <summary>A browser <c>PushSubscription</c> as <c>toJSON()</c> gives it, flattened.</summary>
/// <param name="Endpoint">The push service URL (HTTPS).</param>
/// <param name="P256dh">The key of the browser, base64url.</param>
/// <param name="Auth">The auth secret, base64url.</param>
public sealed record PushDeviceRequest(string Endpoint, string P256dh, string Auth);
