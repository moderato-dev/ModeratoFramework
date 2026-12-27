using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;

namespace Moderato.MultiTenancy.AspNetCore;

internal static class CurrentUserMiddleware
{
    public static RequestDelegate Create(
        RequestDelegate next,
        CurrentUserOptions options,
        WorkOriginOptions origins,
        string ownApplication) => context =>
    {
        context.RequestServices.GetRequiredService<CurrentOriginAccessor>().Set(
            origins.OriginOf(context, ownApplication));
        if (context.User.Identity?.IsAuthenticated == true
            && options.UserIdClaimTypes.Select(type => context.User.FindFirst(type)?.Value).FirstOrDefault(
                id => !string.IsNullOrWhiteSpace(id)) is { } userId)
        {
            context.RequestServices.GetRequiredService<CurrentUserAccessor>().Set(userId, context.User);
        }

        return next(context);
    };
}
