using System.Net.Mail;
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

    public string? ContactName { get; private set; }

    public string? ContactEmail { get; private set; }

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

    public static bool IsValidContactEmail(string? email) =>
        string.IsNullOrWhiteSpace(email)
        || (email.Trim().Length <= StringLengths.Email
            && MailAddress.TryCreate(email.Trim(), out var address)
            && address.Address == email.Trim());

    // The slug stays: it is in every address, and only the platform changes it.
    public void ChangeProfile(string name, string? contactName, string? contactEmail)
    {
        Name = name.Trim();
        ContactName = string.IsNullOrWhiteSpace(contactName) ? null : contactName.Trim();
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim();
    }

    public void Suspend() => Status = TenantStatus.Suspended;

    public void Resume() => Status = TenantStatus.Active;
}
