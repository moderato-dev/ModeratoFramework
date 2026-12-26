using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Turns a role into permissions (ADR-0039): Configuration (<c>Moderato:Identity:RolePermissions</c>, always on), Code
/// (<c>AddRole(role, permissions)</c>) or own (<c>AddRoleProvider&lt;T&gt;()</c>, e.g. the identity module's database
/// roles). The permissions of all providers add up; an unmapped role grants nothing.
/// </summary>
public interface IRoleProvider
{
    /// <summary>The permissions of a role.</summary>
    /// <param name="role">The role.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The permissions; empty when the provider does not know the role.</returns>
    ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(string role, CancellationToken ct);

    /// <summary>Whether the role is switched off here: it then grants nothing, whatever other providers say.</summary>
    ValueTask<bool> IsRoleDisabledAsync(string role, CancellationToken ct) => ValueTask.FromResult(false);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class ConfigurationRoleProvider(
    IOptionsMonitor<ModeratoIdentityOptions> options
) : IRoleProvider
{
    public ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(string role, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyCollection<string>>(
            options.CurrentValue.RolePermissions.TryGetValue(role, out var permissions) ? [.. permissions] : []);
}

internal sealed class CodeRoleProvider : IRoleProvider
{
    private readonly Dictionary<string, HashSet<string>> _roles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RoleLevels> _levels = new(StringComparer.Ordinal);

    public IEnumerable<StaticRole> Roles =>
        _roles.Select(role => new StaticRole(role.Key, _levels[role.Key], [.. role.Value]));

    public void Add(string role, RoleLevels levels, IEnumerable<string> permissions)
    {
        _levels[role] = _levels.GetValueOrDefault(role) | levels;
        if (!_roles.TryGetValue(role, out var set))
            _roles[role] = set = new HashSet<string>(StringComparer.Ordinal);

        set.UnionWith(permissions);
    }

    public ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(string role, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyCollection<string>>(_roles.TryGetValue(role, out var permissions)
            ? permissions
            : []);
}
