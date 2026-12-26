using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.AspNetCore;

/// <summary>What a request says about its tenant, not checked yet: an ID or a slug.</summary>
public sealed class TenantReference
{
    private TenantReference(string value, bool isSlug, Func<TenantSlug, string>? renamedUrl)
    {
        Value = value;
        IsSlug = isSlug;
        RenamedUrl = renamedUrl;
    }

    internal string Value { get; }

    internal bool IsSlug { get; }

    internal Func<TenantSlug, string>? RenamedUrl { get; }

    /// <summary>The request has the tenant ID (GUID).</summary>
    /// <param name="id">The text of the request.</param>
    public static TenantReference ById(string id) => new(id, isSlug: false, renamedUrl: null);

    /// <summary>The request has the slug.</summary>
    /// <param name="slug">The text of the request.</param>
    /// <param name="renamedUrl">The URL of this request with another slug: where to redirect when the tenant was
    /// renamed. Without it a former slug that still redirects simply works.</param>
    public static TenantReference BySlug(string slug, Func<TenantSlug, string>? renamedUrl = null) =>
        new(slug, isSlug: true, renamedUrl);
}
