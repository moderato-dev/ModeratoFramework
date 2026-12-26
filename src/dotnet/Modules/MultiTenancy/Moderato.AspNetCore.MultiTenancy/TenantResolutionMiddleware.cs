using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.MultiTenancy;

internal static partial class TenantResolutionMiddleware
{
    // Before routing: /t/acme/orders becomes /orders on path base /t/acme.
    public static RequestDelegate CreateForAddress(RequestDelegate next, TenantResolutionOptions options)
    {
        var format = options.PathFormat is { } text ? new TenantPathFormat(text) : null;
        return async context =>
        {
            var request = context.Request;
            if (format?.TryMatch(request.Path, options.ReservedNames, out var slug, out var rest) == true)
            {
                context.Features.Set(new TenantPathFeature(slug, request.PathBase));
                request.PathBase = request.PathBase.Add(request.Path.Value![..^(rest.Value ?? "").Length]);
                request.Path = rest;
            }

            var named = await context.RequestServices.GetRequiredService<RequestTenantFinder>().FindInAddressAsync(
                context,
                context.RequestAborted);
            if (!await TryAnswerAsync(context, named))
                await next(context);
        };
    }

    public static RequestDelegate Create(RequestDelegate next, TenantResolutionOptions options) => async context =>
    {
        var services = context.RequestServices;
        var accessor = services.GetRequiredService<TenantContextAccessor>();
        var logger = services.GetRequiredService<ILogger<TenantContextAccessor>>();
        // Also for an endpoint that skips resolution: it may select a tenant itself (TenantSelection).
        using var logScope = accessor.BeginLogScope(logger);
        if (context.GetEndpoint()?.Metadata.GetMetadata<SkipTenantResolutionMetadata>() is not null)
        {
            await next(context);
            return;
        }

        var named = await services.GetRequiredService<RequestTenantFinder>().FindAsync(context, context.RequestAborted);
        if (await TryAnswerAsync(context, named))
            return;

        var isSignedIn = context.User.Identity?.IsAuthenticated == true;
        if (named.Tenant is not { } tenant)
        {
            if (isSignedIn && !IsForPlatformUser(context, options.ClaimType))
            {
                await Problems.Create(StatusCodes.Status403Forbidden, TenancyProblemCodes.TenantRequired,
                    "This request needs a tenant and names none.").ExecuteAsync(context);
                return;
            }

            // Host scope: a user of the platform, or anonymous (authorization answers 401 on protected endpoints).
            await next(context);
            return;
        }

        // The URL or header alone grants nothing; the same answer as for a tenant that does not exist.
        if (isSignedIn && !IsMember(context, options.ClaimType, tenant.Id))
        {
            NotAMember(logger, tenant.Id, options.ClaimType);
            await UnknownAsync(context);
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

    private static bool IsForPlatformUser(HttpContext context, string claimType) =>
        context.GetEndpoint()?.Metadata.GetMetadata<AllowPlatformUserMetadata>() is not null
        && !context.User.HasClaim(claim => claim.Type == claimType);

    private static bool IsMember(HttpContext context, string claimType, TenantId tenant) =>
        context.User.FindAll(claimType).Any(claim => TenantId.TryParse(claim.Value, null, out var id) && id == tenant);

    private static async Task<bool> TryAnswerAsync(HttpContext context, RequestTenant named)
    {
        if (named.ProblemCode == TenancyProblemCodes.TenantUnknown)
        {
            await UnknownAsync(context);
            return true;
        }

        if (named.ProblemCode == TenancyProblemCodes.TenantConflict)
        {
            await Problems.Create(StatusCodes.Status400BadRequest, TenancyProblemCodes.TenantConflict,
                "This request names two different tenants, for example one in the URL and another in a header or the "
                + "session.").ExecuteAsync(context);
            return true;
        }

        if (named.RedirectTo is not { } url)
            return false;

        // Temporary: the app may give the old slug to another tenant later.
        context.Response.StatusCode = StatusCodes.Status307TemporaryRedirect;
        context.Response.Headers.Location = url;
        context.Response.Headers.CacheControl = "no-store";
        return true;
    }

    private static Task UnknownAsync(HttpContext context) =>
        Problems.Create(StatusCodes.Status404NotFound, TenancyProblemCodes.TenantUnknown,
            "The tenant of this request is not known.").ExecuteAsync(context);

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Refused: the user has no claim {ClaimType} for tenant {RequestedTenantId}.")]
    private static partial void NotAMember(ILogger logger, TenantId requestedTenantId, string claimType);
}
