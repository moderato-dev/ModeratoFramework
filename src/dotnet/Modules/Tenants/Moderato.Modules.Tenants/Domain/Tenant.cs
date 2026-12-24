using Moderato.Contracts;
using Moderato.Domain;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Tenants.Domain;

internal sealed class Tenant : AggregateRoot
{
    private Tenant()
    {
    }

    public TenantId Id { get; private set; }

    public TenantSlug Slug { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public TenantStatus Status { get; private set; }

    public static bool IsValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= StringLengths.Name;

    public static Tenant Create(TenantId id, TenantSlug slug, string name) =>
        new() { Id = id, Slug = slug, Name = name.Trim() };

    public void Rename(TenantSlug slug, string name)
    {
        Slug = slug;
        Name = name.Trim();
    }

    public void Suspend() => Status = TenantStatus.Suspended;

    public void Resume() => Status = TenantStatus.Active;
}
