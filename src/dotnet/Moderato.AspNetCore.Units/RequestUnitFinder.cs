using Microsoft.AspNetCore.Http;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class RequestUnitFinder(
    IUnitTree tree,
    IEnumerable<IUnitResolver> resolvers,
    TimeProvider time
)
{
    public async ValueTask<RequestUnit> FindAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var units = await tree.GetAsync(cancellationToken);
        var (unit, redirectTo) = (default(UnitId?), default(string));
        if (context.Features.Get<UnitPathFeature>() is { } path)
        {
            if (Follow(units, path) is not { Count: > 0 } found)
                return new RequestUnit { ProblemCode = UnitProblemCodes.UnitUnknown };

            unit = found[^1].Id;
            if (found.Zip(path.Units).Any(pair => pair.First.Slug.Value != pair.Second.Slug))
            {
                redirectTo = path.PathBaseAbove.Add(path.Format.For(found.Select(node => node.Slug)))
                    .Add(context.Request.Path).ToUriComponent() + context.Request.QueryString;
            }
        }

        foreach (var resolver in resolvers)
        {
            if (await resolver.ResolveAsync(context, cancellationToken) is not { } named)
                continue;

            if (unit is not null && unit != named)
                return new RequestUnit { ProblemCode = UnitProblemCodes.UnitConflict };

            unit = named;
        }

        if (unit is not { } id)
            return new RequestUnit();

        return UnitPath.Find(units, id) is { } unitPath
            ? new RequestUnit { Path = unitPath, RedirectTo = redirectTo }
            : new RequestUnit { ProblemCode = UnitProblemCodes.UnitUnknown };
    }

    // Empty when one level does not exist.
    private List<UnitNode> Follow(UnitTree units, UnitPathFeature path)
    {
        var found = new List<UnitNode>();
        foreach (var (unitType, text) in path.Units)
        {
            if (!UnitSlug.TryParse(text, null, out var slug)
                || units.FindBySlug(unitType, found.Count == 0 ? null : found[^1].Id, slug, time.GetUtcNow()) is not
                    { } unit)
                return [];

            found.Add(unit);
        }

        return found;
    }
}

internal sealed class RequestUnit
{
    public UnitPath? Path { get; init; }

    public string? ProblemCode { get; init; }

    public string? RedirectTo { get; init; }
}
