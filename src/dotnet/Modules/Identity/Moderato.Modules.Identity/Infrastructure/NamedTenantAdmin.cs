namespace Moderato.Modules.Identity.Infrastructure;

// The first admin of a tenant before the first sign-in: at most one row per tenant, gone once the tenant has an admin.
internal sealed class NamedTenantAdmin
{
    public Guid Id { get; init; }

    public required string Email { get; set; }
}
