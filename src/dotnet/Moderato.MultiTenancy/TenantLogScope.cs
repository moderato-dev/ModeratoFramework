using System.Collections;

namespace Moderato.MultiTenancy;

// Read when a line is logged, not when the scope begins: a request can get its tenant later.
internal sealed class TenantLogScope(
    TenantContextAccessor tenant
) : IReadOnlyList<KeyValuePair<string, object?>>
{
    public int Count => Values().Length;

    public KeyValuePair<string, object?> this[int index] => Values()[index];

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() =>
        ((IEnumerable<KeyValuePair<string, object?>>)Values()).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => string.Join(", ", Values().Select(value => $"{value.Key}:{value.Value}"));

    private KeyValuePair<string, object?>[] Values() => (tenant.TenantId, tenant.Slug) switch
    {
        (null, _) => [],
        ({ } id, null) => [new("TenantId", id.ToString())],
        ({ } id, { } slug) => [new("TenantId", id.ToString()), new("TenantSlug", slug.Value)],
    };
}
