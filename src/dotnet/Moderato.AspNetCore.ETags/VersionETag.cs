using System.Globalization;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Moderato.AspNetCore.ETags;

/// <summary>
/// The one <c>ETag</c> format of Moderato: the aggregate version as a strong tag, <c>"42"</c>. Strong, because the
/// version changes with every stored change; the same version always has the same representation for an endpoint.
/// </summary>
public static class VersionETag
{
    /// <summary>The <c>ETag</c> of a version.</summary>
    /// <param name="version">The aggregate version (<c>AggregateRoot.Version</c>), not negative.</param>
    /// <returns>The strong tag <c>"&lt;version&gt;"</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is negative.</exception>
    public static EntityTagHeaderValue From(long version)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(version);
        return new EntityTagHeaderValue(string.Create(CultureInfo.InvariantCulture, $"\"{version}\""));
    }

    /// <summary>
    /// Reads a version from one strong tag in this format; anything else (weak, <c>*</c>, a list) is no version.
    /// </summary>
    /// <param name="value">A header value, e.g. of <c>If-Match</c>.</param>
    /// <param name="version">The version, when this returns <see langword="true"/>.</param>
    /// <returns>Whether <paramref name="value"/> is exactly one version tag.</returns>
    public static bool TryParse(string? value, out long version)
    {
        var tag = value.AsSpan().Trim();
        version = 0;
        return tag.Length > 2 && tag[0] == '"' && tag[^1] == '"'
            && long.TryParse(tag[1..^1], NumberStyles.None, CultureInfo.InvariantCulture, out version);
    }

    /// <summary>
    /// Whether <c>If-None-Match</c> matches <paramref name="etag"/>: <c>*</c>, or any listed tag by weak comparison
    /// (RFC 9110).
    /// </summary>
    /// <param name="ifNoneMatch">The header values.</param>
    /// <param name="etag">The current tag.</param>
    /// <returns>Whether the client has the current representation.</returns>
    internal static bool IsMatchedBy(StringValues ifNoneMatch, EntityTagHeaderValue etag) =>
        ifNoneMatch.Count > 0
        && EntityTagHeaderValue.TryParseList(ifNoneMatch, out var tags)
        && tags.Any(tag => tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(etag, useStrongComparison: false));
}
