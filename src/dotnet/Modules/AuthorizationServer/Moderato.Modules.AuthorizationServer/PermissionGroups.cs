using System.Text.Json;
using Moderato.AspNetCore.Endpoints;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// The permission groups of the app; each is an OAuth scope.
internal sealed class PermissionGroups
{
    private static readonly string[] Reserved =
        [Scopes.OpenId, Scopes.OfflineAccess, Scopes.Profile, Scopes.Email, Scopes.Address, Scopes.Phone, Scopes.Roles];

    private readonly Dictionary<string, HashSet<string>> _groups = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Names => _groups.Keys;

    public void Add(string name, IEnumerable<string> permissions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        // RFC 6749: a scope is printable ASCII without space, quote and backslash.
        if (name.Any(character => character is <= ' ' or > '~' or '"' or '\\') || Reserved.Contains(name))
            throw new ArgumentException($"'{name}' cannot be the name of a permission group.", nameof(name));

        string[] added = [.. permissions];
        if (added.Length == 0 || added.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException($"Name the permissions of the group '{name}'.", nameof(permissions));

        if (added.FirstOrDefault(permission => permission.Any(char.IsWhiteSpace)) is { } wrong)
            throw new ArgumentException($"The permission '{wrong}' contains a space.", nameof(permissions));

        if (!_groups.TryGetValue(name, out var group))
            _groups[name] = group = new HashSet<string>(StringComparer.Ordinal);
        group.UnionWith(added);
    }

    // What an application may ask for. One that registered itself: every group the app has now, never a stored copy.
    public IReadOnlyCollection<string> AllowedFor(
        IReadOnlyDictionary<string, JsonElement> properties,
        IEnumerable<string> permissions) =>
        SelfRegistration.In(properties) is not null
            ? Names
            : [.. permissions
                .Where(permission => permission.StartsWith(Permissions.Prefixes.Scope, StringComparison.Ordinal))
                .Select(permission => permission[Permissions.Prefixes.Scope.Length..])];

    public IReadOnlySet<string> PermissionsOf(IEnumerable<string> names) =>
        names.SelectMany(name => _groups.TryGetValue(name, out var permissions) ? permissions : [])
            .ToHashSet(StringComparer.Ordinal);

    public IEnumerable<string> Failures(PermissionOptions declared) =>
        from permission in PermissionsOf(Names)
        where !declared.Permissions.Contains(permission, StringComparer.Ordinal)
        select $"A permission group names '{permission}', which no module declares (AddPermissions).";
}
