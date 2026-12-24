using Microsoft.Extensions.Options;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy;

internal sealed class MultiTenancyOptionsValidator(
    Func<bool> isConfigurationUsed
) : IValidateOptions<MultiTenancyOptions>
{
    private const string Tenants = $"{MultiTenancyOptions.SectionName}:{nameof(MultiTenancyOptions.Tenants)}";

    public ValidateOptionsResult Validate(string? name, MultiTenancyOptions options)
    {
        if (!isConfigurationUsed())
            return ValidateOptionsResult.Skip;

        if (options.Tenants.Count == 0)
            return ValidateOptionsResult.Fail($"{Tenants} is empty; list at least one tenant.");

        string[] failures =
        [
            .. options.Tenants.SelectMany(ProblemsOf),
            .. options.Tenants.Where(tenant => IdOf(tenant) is not null).GroupBy(IdOf)
                .Where(group => group.Count() > 1)
                .Select(group => $"{Tenants}: id '{group.Key}' is used by more than one tenant "
                    + $"({string.Join(", ", group.Select(tenant => tenant.Slug))}); give each its own GUID."),
            .. options.Tenants.Where(HasValidSlug).GroupBy(tenant => tenant.Slug, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => $"{Tenants}: slug '{group.Key}' is used by more than one tenant."),
        ];
        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ProblemsOf(TenantOptions tenant, int index)
    {
        if (IdOf(tenant) is null)
        {
            yield return $"{Tenants}:{index}:{nameof(TenantOptions.Id)} is '{tenant.Id}'; a tenant needs its own GUID "
                + "that never changes. The readable name goes in Slug.";
        }

        if (!HasValidSlug(tenant))
        {
            yield return $"{Tenants}:{index}:{nameof(TenantOptions.Slug)} is '{tenant.Slug}'; a slug has lowercase "
                + "letters, digits and inner hyphens, at most 63 characters (acme).";
        }

        if (string.IsNullOrWhiteSpace(tenant.Name))
            yield return $"{Tenants}:{index}:{nameof(TenantOptions.Name)} is missing.";
    }

    private static TenantId? IdOf(TenantOptions tenant) =>
        TenantId.TryParse(tenant.Id, null, out var id) && id != default ? id : null;

    private static bool HasValidSlug(TenantOptions tenant) => TenantSlug.TryParse(tenant.Slug, null, out _);
}
