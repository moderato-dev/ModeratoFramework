using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Units;

namespace Moderato.AspNetCore.Units;

internal static class UnitResolutionMiddleware
{
    // /w/core/p/studio/items becomes /items on path base /w/core/p/studio.
    public static RequestDelegate CreateForAddress(RequestDelegate next, UnitResolutionOptions options) => context =>
    {
        var request = context.Request;
        // An app with only its own resolvers has no format: its paths stay as they are.
        if (options.Formats.Count == 0)
        {
            return next(context);
        }

        var match = options.Formats
            .Select(format => (Format: format, Units: format.Match(request.Path, out var rest), Path: rest))
            .MaxBy(found => found.Units.Count);
        if (match.Units is { Count: > 0 })
        {
            context.Features.Set(new UnitPathFeature(match.Format, match.Units, request.PathBase));
            request.PathBase = request.PathBase.Add(request.Path.Value![..^(match.Path.Value ?? "").Length]);
            request.Path = match.Path;
            // Routing may have run for the tenant already, on the path with the unit: once more.
            context.SetEndpoint(null);
            request.RouteValues.Clear();
        }

        return next(context);
    };

    public static RequestDelegate Create(RequestDelegate next) => async context =>
    {
        // Authorization answers 401 first: who is not signed in does not find out which units exist.
        if (context.GetEndpoint() is not { } endpoint || IsRefusedAnyway(context, endpoint))
        {
            await next(context);
            return;
        }

        var named = await context.RequestServices.GetRequiredService<RequestUnitFinder>().FindAsync(
            context,
            context.RequestAborted);
        if (named.ProblemCode is { } code)
        {
            await (code == UnitProblemCodes.UnitConflict
                ? Problems.Create(
                    StatusCodes.Status400BadRequest,
                    code,
                    "This request names two different units, for example one in the URL and another in a header.")
                : Problems.Unknown()).ExecuteAsync(context);
            return;
        }

        if (named.RedirectTo is { } url)
        {
            // Temporary: the app may give the old slug to another unit later.
            context.Response.StatusCode = StatusCodes.Status307TemporaryRedirect;
            context.Response.Headers.Location = url;
            context.Response.Headers.CacheControl = "no-store";
            return;
        }

        if (endpoint.Metadata.GetMetadata<RequiredUnitMetadata>() is { } required
            && named.Path?.Find(required.UnitType) is null)
        {
            await Problems.Create(
                StatusCodes.Status404NotFound,
                UnitProblemCodes.UnitRequired,
                $"This only exists in a {UnitPathFormat.NameOf(required.UnitType)}.").ExecuteAsync(context);
            return;
        }

        if (context.Features.Get<CredentialUnitsFeature>() is { } limited
            && (named.Path is not { } inside || !inside.Units.Any(unit => limited.Units.Contains(unit.Value))))
        {
            await Problems.Create(
                StatusCodes.Status403Forbidden,
                UnitProblemCodes.UnitNotAllowed,
                "The credential of this request is not for this unit.").ExecuteAsync(context);
            return;
        }

        if (named.Path is { } path)
        {
            context.RequestServices.GetRequiredService<UnitContextAccessor>().Set(path);
            // The audit log names the unit of the work.
            var origin = context.RequestServices.GetRequiredService<CurrentOriginAccessor>();
            origin.Set(origin.Origin with { UnitId = path.Units[^1].Value.Value });
        }

        await next(context);
    };

    private static bool IsRefusedAnyway(HttpContext context, Endpoint endpoint) =>
        context.User.Identity?.IsAuthenticated != true
        && endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null
        && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
}
