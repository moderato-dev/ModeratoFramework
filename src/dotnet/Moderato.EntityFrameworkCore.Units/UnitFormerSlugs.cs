using System.Text.Json;
using Moderato.Units.Abstractions;

namespace Moderato.EntityFrameworkCore.Units;

// JSON on the row of the unit: a former slug moves along with its unit, and one query shows a slug as current or former.
internal static class UnitFormerSlugs
{
    public static IReadOnlyList<FormerUnitSlug> Read(string? stored) =>
        stored is null ? [] : JsonSerializer.Deserialize<List<FormerUnitSlug>>(stored, JsonSerializerOptions.Web) ?? [];

    public static string? Write(IReadOnlyCollection<FormerUnitSlug> slugs) =>
        slugs.Count == 0 ? null : JsonSerializer.Serialize(slugs, JsonSerializerOptions.Web);
}
