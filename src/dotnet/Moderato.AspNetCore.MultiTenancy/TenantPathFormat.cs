using Microsoft.AspNetCore.Http;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.MultiTenancy;

internal sealed class TenantPathFormat
{
    private const string Placeholder = "{tenant}";

    private readonly string[] _segments;

    public TenantPathFormat(string format)
    {
        _segments = format.Split('/');
        if (_segments[0].Length > 0
            || _segments.Skip(1).Any(string.IsNullOrEmpty)
            || _segments.Count(segment => segment == Placeholder) != 1
            || _segments.Any(segment => segment != Placeholder && segment.AsSpan().ContainsAny('{', '}')))
        {
            throw new ArgumentException(
                $"'{format}' is not a tenant path: whole segments with {Placeholder} once, such as /t/{Placeholder}.",
                nameof(format));
        }
    }

    // /{tenant}: any first segment could be one, so files and the app's own paths must be told apart.
    private bool IsTenantFirst => _segments[1] == Placeholder;

    public string For(TenantSlug slug) =>
        string.Join('/', _segments.Select(segment => segment == Placeholder ? slug.Value : segment));

    public bool TryMatch(PathString path, ICollection<string> reservedNames, out string slug, out PathString rest)
    {
        (slug, rest) = ("", path);
        var segments = (path.Value ?? "").Split('/');
        if (segments.Length < _segments.Length)
            return false;

        for (var i = 0; i < _segments.Length; i++)
        {
            if (_segments[i] == Placeholder)
                slug = segments[i];
            else if (!string.Equals(_segments[i], segments[i], StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (slug.Length == 0
            || (IsTenantFirst && (reservedNames.Contains(slug) || !TenantSlug.TryParse(slug, null, out _))))
            return false;

        rest = segments.Length == _segments.Length
            ? PathString.Empty
            : new PathString("/" + string.Join('/', segments[_segments.Length..]));
        return true;
    }
}

/// <summary>The path of the request named its tenant: the app sees <c>/orders</c> on path base <c>/t/acme</c>.
/// Absent when it named none.</summary>
public sealed class TenantPathFeature
{
    internal TenantPathFeature(string slug, PathString rootPathBase) => (Slug, RootPathBase) = (slug, rootPathBase);

    /// <summary>The slug as the URL has it, not checked yet.</summary>
    public string Slug { get; }

    /// <summary>The path base without the tenant, for the few URLs all tenants share (the redirect URI of an identity
    /// provider).</summary>
    public PathString RootPathBase { get; }
}
