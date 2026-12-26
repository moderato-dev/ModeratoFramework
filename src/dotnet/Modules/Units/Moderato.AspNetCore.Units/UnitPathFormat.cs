using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moderato.Units;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units;

// "/w/{workspace}/p/{project}": per level its literal segments, then the slug.
internal sealed class UnitPathFormat
{
    private readonly List<Level> _levels = [];

    public UnitPathFormat(string text, Type unitType)
    {
        Text = text;
        Type[] types = [.. UnitTypes.Above(unitType).Reverse(), unitType];
        var segments = text.Split('/');
        var literals = new List<string>();
        var isValid = segments[0].Length == 0;
        foreach (var segment in segments.Skip(1))
        {
            if (!segment.AsSpan().ContainsAny('{', '}'))
            {
                isValid &= segment.Length > 0;
                literals.Add(segment);
                continue;
            }

            isValid &= literals.Count > 0 && _levels.Count < types.Length
                && segment == $"{{{NameOf(types[_levels.Count])}}}";
            if (!isValid)
                break;

            _levels.Add(new Level(types[_levels.Count], [.. literals]));
            literals.Clear();
        }

        if (!isValid || literals.Count > 0 || _levels.Count != types.Length)
        {
            var example = string.Concat(types.Select(type => $"/{NameOf(type)[0]}/{{{NameOf(type)}}}"));
            throw new ArgumentException(
                $"'{text}' is not a path of a {unitType.Name}: name every level once, highest first, each after a "
                + $"fixed segment that tells it from a page, such as {example}.",
                nameof(text));
        }
    }

    public string Text { get; }

    public static string NameOf(Type unitType) => JsonNamingPolicy.CamelCase.ConvertName(unitType.Name);

    public bool IsFor(Type unitType) => _levels.Exists(level => level.UnitType == unitType);

    // The levels the path has, highest first; none = the path is in no unit.
    public IReadOnlyList<NamedUnit> Match(PathString path, out PathString rest)
    {
        rest = path;
        var segments = (path.Value ?? "").Split('/');
        var found = new List<NamedUnit>();
        var next = 1;
        foreach (var level in _levels)
        {
            var slugAt = next + level.Literals.Length;
            if (slugAt >= segments.Length || segments[slugAt].Length == 0
                || !level.Literals.SequenceEqual(
                    segments.Skip(next).Take(level.Literals.Length),
                    StringComparer.OrdinalIgnoreCase))
                break;

            found.Add(new NamedUnit(level.UnitType, segments[slugAt]));
            next = slugAt + 1;
        }

        if (found.Count > 0)
        {
            rest = next == segments.Length
                ? PathString.Empty
                : new PathString("/" + string.Join('/', segments[next..]));
        }

        return found;
    }

    public string For(IEnumerable<UnitSlug> slugs) => string.Concat(_levels.Zip(
        slugs,
        (level, slug) => $"/{string.Join('/', level.Literals)}/{slug.Value}"));

    private sealed record Level(Type UnitType, string[] Literals);
}

internal sealed record NamedUnit(Type UnitType, string Slug);

// The path of the request named its unit: the app sees /items on path base /t/acme/w/core/p/studio.
internal sealed record UnitPathFeature(UnitPathFormat Format, IReadOnlyList<NamedUnit> Units, PathString PathBaseAbove);
