using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Units;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Units;

/// <summary>The endpoints behind the breadcrumb of the shell.</summary>
public static class UnitBreadcrumbEndpoints
{
    private const int MaxOptions = 20;

    /// <summary>Maps, under <c>/api/moderato/units</c>: <c>/current</c>, the units of the current path, and
    /// <c>/options?unitType=project&amp;search=stu</c>, the units next to that level that the user may see
    /// (<see cref="UnitResolutionBuilder.ListWith{TUnit}"/>). <c>UseModerato()</c> calls it.</summary>
    /// <param name="app">The route builder.</param>
    public static IEndpointRouteBuilder MapModeratoUnitBreadcrumb(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var units = app.MapGroup(ModuleRoutes.FrameworkPrefix + "/units").RequireAuthorization()
            .ExcludeFromDescription();
        units.MapGet("/current", CurrentAsync);
        units.MapGet("/options", OptionsAsync);
        return app;
    }

    private static async Task<IResult> CurrentAsync(
        [FromServices] IUnitContext unitContext,
        [FromServices] IUnitAccess access,
        [FromServices] IOptions<UnitResolutionOptions> options,
        CancellationToken cancellationToken)
    {
        if (unitContext.Path is not { } path)
            return TypedResults.Ok(new UnitBreadcrumb { Levels = [] });

        var (unitType, id) = path.Units[^1];
        if (!options.Value.ListPermissions.TryGetValue(unitType, out var permission))
            return Problems.Unknown();

        var visible = await access.GetAsync(permission, cancellationToken);
        if (!visible.Contains(id))
            return Problems.Unknown();

        return TypedResults.Ok(new UnitBreadcrumb
        {
            Levels = [.. visible.Tree.WithAbove(id).Reverse().Select(unit => new UnitBreadcrumbLevel
            {
                UnitType = UnitPathFormat.NameOf(unit.UnitType),
                Id = unit.Id,
                Slug = unit.Slug,
                Name = unit.Name,
                IsArchived = visible.Tree.IsArchived(unit.Id),
                HasList = options.Value.ListPermissions.ContainsKey(unit.UnitType),
            })],
        });
    }

    // From memory: the tree of the tenant is there already for the path of this request.
    private static async Task<IResult> OptionsAsync(
        [FromQuery] string unitType,
        [FromQuery] string? search,
        [FromServices] IUnitContext unitContext,
        [FromServices] IUnitAccess access,
        [FromServices] IOptions<UnitResolutionOptions> options,
        CancellationToken cancellationToken)
    {
        var (type, permission) = options.Value.ListPermissions.FirstOrDefault(
            listed => UnitPathFormat.NameOf(listed.Key) == unitType);
        var parentType = type is null ? null : UnitTypes.ParentOf(type);
        var parent = parentType is null ? null : unitContext.Path?.Find(parentType);
        if (type is null || (parentType is not null && parent is null))
            return Problems.Unknown();

        var visible = await access.GetAsync(permission, cancellationToken);
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        var found = visible.Tree.Units
            .Where(unit => unit.UnitType == type && unit.ParentId == parent
                && !visible.Tree.IsArchived(unit.Id) && visible.Contains(unit.Id)
                && (string.IsNullOrWhiteSpace(search) || compare.IndexOf(
                    unit.Name,
                    search.Trim(),
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))
            .OrderBy(unit => unit.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(unit => unit.Id.Value)
            .Take(MaxOptions + 1)
            .Select(unit => new UnitOption { Id = unit.Id, Slug = unit.Slug, Name = unit.Name })
            .ToList();
        return TypedResults.Ok(new UnitOptions
        {
            Items = [.. found.Take(MaxOptions)],
            HasMore = found.Count > MaxOptions,
        });
    }
}
