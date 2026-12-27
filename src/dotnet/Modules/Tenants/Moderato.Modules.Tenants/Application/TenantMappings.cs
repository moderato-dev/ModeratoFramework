using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Domain;

namespace Moderato.Modules.Tenants.Application;

internal static class TenantMappings
{
    public static TenantResponse ToResponse(this Tenant tenant, IEnumerable<SlugClaim> claims, DateTimeOffset now) =>
        new()
        {
            TenantId = tenant.Id,
            Slug = tenant.Slug,
            Name = tenant.Name,
            IsSuspended = tenant.Status == MultiTenancy.Primitives.TenantStatus.Suspended,
            FormerSlugs =
            [
                .. claims
                    .Where(claim => claim.Slug != tenant.Slug && !claim.IsFree(now))
                    .OrderBy(claim => claim.Slug.Value, StringComparer.Ordinal)
                    .Select(claim => new FormerSlugItem { Slug = claim.Slug, FreeFrom = claim.FreeFrom }),
            ],
            Version = tenant.Version,
        };

    public static TenantProfileResponse ToProfile(this Tenant tenant) =>
        new()
        {
            Name = tenant.Name,
            ContactName = tenant.ContactName,
            ContactEmail = tenant.ContactEmail,
            Version = tenant.Version,
        };
}
