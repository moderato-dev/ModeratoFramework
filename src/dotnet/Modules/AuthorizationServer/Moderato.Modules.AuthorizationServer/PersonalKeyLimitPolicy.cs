using Microsoft.Extensions.Options;

namespace Moderato.Modules.AuthorizationServer;

// What a personal key may do now: the app's limits, tightened by the tenant's. Read at every call.
internal sealed class PersonalKeyLimitPolicy(
    PersonalKeyGroups app,
    IOptionsMonitor<AuthorizationServerOptions> options
)
{
    // No tenant: the app's limits.
    public PersonalKeyLimit For(string? tenant)
    {
        var settings = options.CurrentValue;
        IEnumerable<string> groups = app.Names;
        var longest = settings.PersonalKeyMaximumLifetime;
        var isAllowed = true;
        if (tenant is not null && settings.TenantPersonalKeys.TryGetValue(tenant, out var limits))
        {
            isAllowed = limits.IsAllowed;
            if (limits.Groups.Count > 0)
                groups = groups.Intersect(limits.Groups, StringComparer.Ordinal);

            if (limits.MaximumLifetime is { } shorter && shorter < longest)
                longest = shorter;
        }

        return new PersonalKeyLimit(isAllowed, groups.ToHashSet(StringComparer.Ordinal), longest);
    }

    // The strictest of several tenants.
    public PersonalKeyLimit For(IReadOnlyCollection<string> tenants)
    {
        if (tenants.Count == 0)
            return For((string?)null);

        var all = tenants.Select(For).ToList();
        var groups = all[0].Groups.ToHashSet(StringComparer.Ordinal);
        foreach (var limit in all)
            groups.IntersectWith(limit.Groups);

        return new PersonalKeyLimit(all.All(limit => limit.IsAllowed), groups, all.Min(limit => limit.Longest));
    }
}

internal sealed record PersonalKeyLimit(bool IsAllowed, IReadOnlySet<string> Groups, TimeSpan Longest);
