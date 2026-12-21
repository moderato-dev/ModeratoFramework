namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Options of the permission policies (<see cref="PermissionServiceCollectionExtensions.AddPermissions"/>).
/// </summary>
public sealed class PermissionOptions
{
    private readonly List<string> _permissions = [];

    /// <summary>
    /// The claim that carries a permission, one claim per permission. Default <c>permission</c>, as the test sign-in of
    /// <c>Moderato.Testing.Integration</c> issues it. Set it to what the identity provider (or a claims transformation)
    /// issues.
    /// </summary>
    public string ClaimType { get; set; } = "permission";

    /// <summary>The declared permissions, in the order declared, without duplicates.</summary>
    public IReadOnlyList<string> Permissions => _permissions;

    internal void Add(IEnumerable<string> permissions)
    {
        foreach (var permission in permissions)
        {
            if (!_permissions.Contains(permission, StringComparer.Ordinal))
                _permissions.Add(permission);
        }
    }
}
