using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Authorization;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Notifications.Inbox;

namespace Moderato.AspNetCore.Notifications;

/// <summary>Maps the inbox endpoints.</summary>
public static class InboxEndpointRouteBuilderExtensions
{
    /// <summary>Maps the inbox of the signed-in user in the open tenant; without tenants it is the inbox of the user.
    /// Needs <c>AddModeratoNotificationInbox</c>.</summary>
    /// <param name="app">The routes.</param>
    /// <param name="pattern">The route of the group.</param>
    /// <returns>The group, for more conventions.</returns>
    public static RouteGroupBuilder MapNotificationInbox(
        this IEndpointRouteBuilder app, [StringSyntax("Route")] string pattern = "/api/notifications")
    {
        ArgumentNullException.ThrowIfNull(app);
        var group = app.MapGroup(pattern);
        group.RequireAuthorization();
        group.MapGet(
                "/state",
                Task<IResult> (HttpContext context) => ForUser(context, async (user, tenant, service) =>
                    TypedResults.Ok(await service.GetStateAsync(user, tenant, context.RequestAborted))))
            .WithName("GetNotificationInboxState")
            .Produces<InboxState>();
        group.MapGet(
                "/",
                (HttpContext context, bool? archived, int? skip, int? take) =>
                    ForUser(context, async (user, tenant, service) => TypedResults.Ok((await service.ListAsync(
                        user, tenant, archived ?? false, skip ?? 0, take ?? 20, context.RequestAborted)).ToResponse())))
            .WithName("ListNotificationInbox")
            .Produces<InboxListResponse>();
        group.MapGet(
                "/{id:guid}",
                Task<IResult> (Guid id, HttpContext context) => ForUser(context, async (user, tenant, service) =>
                    await service.GetAsync(user, tenant, id, context.RequestAborted) is { } item
                        ? TypedResults.Ok(item.ToResponse())
                        : Problems.From(new InboxErrors.NotFound(id))))
            .WithName("GetNotification")
            .Produces<InboxItemResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost(
                "/{id:guid}/read",
                (Guid id, InboxDeviceRequest? request, HttpContext context) => ForItem(
                    context, id, (user, tenant, service) => service.MarkReadAsync(
                        user, tenant, id, DeviceOf(request), context.RequestAborted)))
            .WithName("MarkNotificationRead")
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost(
                "/read-all",
                (InboxDeviceRequest? request, HttpContext context) => ForUser(context, async (user, tenant, service) =>
                    TypedResults.Ok(await service.MarkAllReadAsync(
                        user, tenant, DeviceOf(request), context.RequestAborted))))
            .WithName("MarkAllNotificationsRead")
            .Produces<int>();
        group.MapPost(
                "/{id:guid}/archive",
                (Guid id, HttpContext context) => ForItem(
                    context, id, (user, tenant, service) => service.ArchiveAsync(
                        user, tenant, id, context.RequestAborted)))
            .WithName("ArchiveNotification")
            .ProducesProblem(StatusCodes.Status404NotFound);
        return group;
    }

    private static string DeviceOf(InboxDeviceRequest? request) =>
        string.IsNullOrWhiteSpace(request?.Device) ? "unknown" : request.Device;

    private static async Task<IResult> ForItem(
        HttpContext context, Guid id, Func<string, Guid?, InboxService, Task<bool>> change) =>
        await ForUser(context, async (user, tenant, service) => await change(user, tenant, service)
            ? TypedResults.NoContent()
            : Problems.From(new InboxErrors.NotFound(id)));

    private static async Task<IResult> ForUser(
        HttpContext context, Func<string, Guid?, InboxService, Task<IResult>> run)
    {
        if (context.User.FindUserId() is not { } user)
            return TypedResults.Unauthorized();

        var tenant = context.RequestServices.GetService<ITenantContext>()?.TenantId?.Value;
        return await run(user, tenant, context.RequestServices.GetRequiredService<InboxService>());
    }
}
