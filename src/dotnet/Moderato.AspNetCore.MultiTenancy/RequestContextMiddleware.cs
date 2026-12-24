using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;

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
