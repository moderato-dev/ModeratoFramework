namespace Moderato.AspNetCore.Identity;

/// <summary>The permissions a set of roles grants, over all role providers; a role that is switched off grants
/// nothing.</summary>
public interface IRolePermissions
{
    /// <summary>The permissions of <paramref name="roles"/> together, sorted.</summary>
    ValueTask<IReadOnlyList<string>> GetAsync(IEnumerable<string> roles, CancellationToken ct);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class RolePermissions(
    IEnumerable<IRoleProvider> providers
) : IRolePermissions
{
    public async ValueTask<IReadOnlyList<string>> GetAsync(IEnumerable<string> roles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(roles);
        var granted = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            if (await IsSwitchedOffAsync(role, ct))
                continue;

            foreach (var provider in providers)
                granted.UnionWith(await provider.GetPermissionsAsync(role, ct));
        }

        return [.. granted];
    }

    private async ValueTask<bool> IsSwitchedOffAsync(string role, CancellationToken ct)
    {
        foreach (var provider in providers)
        {
            if (await provider.IsRoleDisabledAsync(role, ct))
                return true;
        }

        return false;
    }
}
