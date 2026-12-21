using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Fills the request scope's <see cref="CurrentUserAccessor"/> from the principal.</summary>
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

/// <summary>Resolves the request's tenant into its <see cref="TenantContextAccessor"/>.</summary>
internal static class TenantResolutionMiddleware
{
    public static RequestDelegate Create(RequestDelegate next, TenantResolutionOptions options) => async context =>
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<SkipTenantResolutionMetadata>() is not null)
        {
            await next(context);
            return;
        }

        var services = context.RequestServices;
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
            || await services.GetRequiredService<ITenantCatalog>().FindAsync(tenantId, context.RequestAborted) is null)
        {
            await Problems.Create(options.UnknownTenantStatusCode, TenancyProblemCodes.TenantUnknown,
                "The tenant of this request is not known.").ExecuteAsync(context);
            return;
        }

        services.GetRequiredService<TenantContextAccessor>().Set(tenantId);
        await next(context);
    };
}
