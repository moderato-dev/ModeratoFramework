using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.MultiTenancy;

internal static class CurrentUserMiddleware
{
    public static RequestDelegate Create(RequestDelegate next, CurrentUserOptions options) => context =>
    {
        if (context.User.Identity?.IsAuthenticated == true
            && options.UserIdClaimTypes.Select(type => context.User.FindFirst(type)?.Value).FirstOrDefault(
                id => !string.IsNullOrWhiteSpace(id)) is { } userId)
        {
            context.RequestServices.GetRequiredService<CurrentUserAccessor>().Set(userId, context.User);
        }

        return next(context);
    };
}

internal static class TenantResolutionMiddleware
{
    public static RequestDelegate Create(RequestDelegate next, TenantResolutionOptions options) => async context =>
    {
        var services = context.RequestServices;
        var accessor = services.GetRequiredService<TenantContextAccessor>();
        // Also for an endpoint that skips resolution: it may select a tenant itself (TenantSelection).
        using var logScope = accessor.BeginLogScope(
            services.GetRequiredService<ILogger<TenantContextAccessor>>());
        if (context.GetEndpoint()?.Metadata.GetMetadata<SkipTenantResolutionMetadata>() is not null)
        {
            await next(context);
            return;
        }

        var raw = await services.GetRequiredService<ITenantResolver>().ResolveAsync(context, context.RequestAborted);
        if (raw is null)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                await Problems.Create(StatusCodes.Status403Forbidden, TenancyProblemCodes.TenantRequired,
                    "This request needs a tenant and names none.").ExecuteAsync(context);
                return;
            }

            await next(context);   // anonymous: host scope; authorization answers 401 on protected endpoints
            return;
        }

        if (!TenantId.TryParse(raw, null, out var tenantId)
            || await services.GetRequiredService<ITenantCatalog>().FindAsync(
                tenantId,
                context.RequestAborted) is not { } tenant)
        {
            await Problems.Create(options.UnknownTenantStatusCode, TenancyProblemCodes.TenantUnknown,
                "The tenant of this request is not known.").ExecuteAsync(context);
            return;
        }

        if (tenant.IsSuspended)
        {
            await Problems.Create(StatusCodes.Status403Forbidden, TenancyProblemCodes.TenantSuspended,
                "This tenant is suspended.").ExecuteAsync(context);
            return;
        }

        accessor.Set(tenant);
        await next(context);
    };
}
