namespace Moderato.Testing.Integration;

/// <summary>
/// Who a test client signs in as, sent in the <see cref="TestAuthenticationHeaders"/>. Immutable; start from
/// <see cref="Default"/>: <c>TestUser.Default.WithId("u1").InTenant(acmeId).WithPermissions("accounts.open")</c>.
/// </summary>
public sealed record TestUser
{
    /// <summary>The user ID when none is given.</summary>
    public const string DefaultId = "test-user";

    private TestUser()
    {
    }

    /// <summary>The user <see cref="DefaultId"/>: no tenant, no permissions, no roles.</summary>
    public static TestUser Default { get; } = new();

    /// <summary>The user ID.</summary>
    public string Id { get; private init; } = DefaultId;

    /// <summary>The tenant ID, or <see langword="null"/> for none.</summary>
    public string? TenantId { get; private init; }

    /// <summary>The permissions (= policy names).</summary>
    public IReadOnlyList<string> Permissions { get; private init; } = [];

    /// <summary>The roles.</summary>
    public IReadOnlyList<string> Roles { get; private init; } = [];

    /// <summary>Sets the user ID.</summary>
    /// <param name="id">The user ID.</param>
    /// <returns>A copy with this ID.</returns>
    public TestUser WithId(string id) => this with { Id = HeaderValue(id, nameof(id)) };

    /// <summary>Sets the tenant.</summary>
    /// <param name="tenantId">The tenant ID.</param>
    /// <returns>A copy in this tenant.</returns>
    public TestUser InTenant(string tenantId) => this with { TenantId = HeaderValue(tenantId, nameof(tenantId)) };

    /// <summary>Adds permissions.</summary>
    /// <param name="permissions">Permission (= policy) names.</param>
    /// <returns>A copy with these permissions added.</returns>
    public TestUser WithPermissions(params IEnumerable<string> permissions) =>
        this with
        {
            Permissions = [
                .. Permissions,
                .. permissions.Select(permission => HeaderValue(permission, nameof(permissions)))
            ]
        };

    /// <summary>Adds roles.</summary>
    /// <param name="roles">Role names.</param>
    /// <returns>A copy with these roles added.</returns>
    public TestUser WithRoles(params IEnumerable<string> roles) =>
        this with { Roles = [.. Roles, .. roles.Select(role => HeaderValue(role, nameof(roles)))] };

    internal void ApplyTo(HttpClient client)
    {
        var headers = client.DefaultRequestHeaders;
        headers.Add(TestAuthenticationHeaders.UserId, Id);
        if (TenantId is not null)
            headers.Add(TestAuthenticationHeaders.TenantId, TenantId);
        if (Permissions.Count > 0)
            headers.Add(TestAuthenticationHeaders.Permissions, Permissions);
        if (Roles.Count > 0)
            headers.Add(TestAuthenticationHeaders.Roles, Roles);
    }

    private static string HeaderValue(string value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value, parameterName);
        if (value.Length == 0 || value != value.Trim() || value.Contains(',', StringComparison.Ordinal) || value.Any(
            char.IsControl))
        {
            throw new ArgumentException(
                $"'{value}' cannot travel in a test authentication header: it must be non-empty, without surrounding "
                + "spaces, commas or control characters.",
                parameterName);
        }

        return value;
    }
}
