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

    public void Add(string role, IEnumerable<string> permissions)
    {
        if (!_roles.TryGetValue(role, out var set))
            _roles[role] = set = new HashSet<string>(StringComparer.Ordinal);

        set.UnionWith(permissions);
    }

    public ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(string role, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyCollection<string>>(_roles.TryGetValue(role, out var permissions)
            ? permissions
            : []);
}
