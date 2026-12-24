using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Domain;

// The row is the claim: one tenant holds a slug, now or after a rename. No row: the slug is free.
internal sealed class SlugClaim
{
    private SlugClaim()
    {
    }

    public TenantSlug Slug { get; private set; }

    public TenantId TenantId { get; private set; }

    public DateTimeOffset? FreeFrom { get; private set; }

    public static SlugClaim Of(Tenant tenant) => new() { Slug = tenant.Slug, TenantId = tenant.Id };

    public bool IsFree(DateTimeOffset now) => FreeFrom <= now;

    public bool CanBeTakenBy(TenantId tenantId, DateTimeOffset now) => TenantId == tenantId || IsFree(now);

    public void Take(TenantId tenantId)
    {
        TenantId = tenantId;
        FreeFrom = null;
    }

    public void Retire(DateTimeOffset? freeFrom) => FreeFrom = freeFrom;
}
