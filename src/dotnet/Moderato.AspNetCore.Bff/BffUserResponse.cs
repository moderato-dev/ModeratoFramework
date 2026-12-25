using System.Text.Json.Serialization;

namespace Moderato.AspNetCore.Bff;

/// <summary>The body of <c>GET /bff/user</c>: <c>BffUserResponse</c> of <c>@moderato-dev/shell</c>.</summary>
/// <param name="Sub">The user id (<c>sub</c>).</param>
/// <param name="Name">The display name.</param>
/// <param name="Email">The e-mail address; left out when unknown.</param>
/// <param name="TenantId">The tenant id (a GUID); left out when the user has none.</param>
/// <param name="TenantSlug">The tenant's readable name, to show; left out when the user has no known tenant.</param>
/// <param name="Permissions">The permissions, ordered (partial authorization in the UI; the API enforces).</param>
/// <param name="LogoutUrl">The logout URL with this session's id; the shell appends <c>&amp;returnUrl=</c>.</param>
public sealed record BffUserResponse(
    string Sub,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Email,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TenantId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TenantSlug,
    IReadOnlyList<string> Permissions,
    Uri LogoutUrl
)
{
    /// <summary>The app finds the tenant in the session or the URL, and there is none: a user of the platform, or one
    /// who belongs to no tenant yet. Left out when false.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsTenantMissing { get; init; }

    /// <summary>The language the user chose in the own profile; left out: the browser's.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Language { get; init; }

    /// <summary>How long ago the user signed in, in seconds: a locked screen opens for a later sign-in only.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? SignedInSecondsAgo { get; init; }

    /// <summary>Seconds without a key, click or touch before the screen locks
    /// (<see cref="BffSessionSettings.LockAfter"/>); left out when it never does.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? LockAfterSeconds { get; init; }
}
