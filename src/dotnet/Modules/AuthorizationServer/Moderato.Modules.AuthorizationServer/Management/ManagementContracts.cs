using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.AuthorizationServer.Management;

/// <summary>An application, with the number of its connections.</summary>
public sealed record ApplicationItem
{
    /// <summary>The client ID.</summary>
    /// <example>reporting</example>
    public required string ClientId { get; init; }

    /// <summary>The name the application gave itself, if any.</summary>
    /// <example>Reporting</example>
    public required string? DisplayName { get; init; }

    /// <summary>What kind of program it is.</summary>
    /// <example>ApiClient</example>
    public required ApplicationKind Kind { get; init; }

    /// <summary>Whether the app or its allow-list knows it; if not, its name proves nothing.</summary>
    /// <example>true</example>
    public required bool IsVerified { get; init; }

    /// <summary>The number of working connections the caller may see.</summary>
    /// <example>12</example>
    public required int Connections { get; init; }
}

/// <summary>An application that works as a user in a tenant.</summary>
public sealed record ConnectionItem
{
    /// <summary>The key to end the connection with.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d49</example>
    public required Guid ConnectionId { get; init; }

    /// <summary>The user it belongs to.</summary>
    /// <example>0193a6f2-1111-7d2e-9b10-5f3c2a1e8d49</example>
    public required string UserId { get; init; }

    /// <summary>The name of the user, if known.</summary>
    /// <example>Ada Lovelace</example>
    public required string? UserName { get; init; }

    /// <summary>The client ID of the application.</summary>
    /// <example>reporting</example>
    public required string ClientId { get; init; }

    /// <summary>The name the application gave itself, if any.</summary>
    /// <example>Reporting</example>
    public required string? DisplayName { get; init; }

    /// <summary>Whether the app or its allow-list knows it; if not, its name proves nothing.</summary>
    /// <example>true</example>
    public required bool IsVerified { get; init; }

    /// <summary>The permission groups it has.</summary>
    /// <example>["read"]</example>
    public required IReadOnlyList<string> PermissionGroups { get; init; }

    /// <summary>The tenant it works in; empty in an app without tenants.</summary>
    /// <example>Acme</example>
    public required string? TenantName { get; init; }

    /// <summary>When the user connected it.</summary>
    /// <example>2026-12-01T09:00:00+00:00</example>
    public required DateTimeOffset ConnectedAt { get; init; }
}

/// <summary>A personal key; never its secret.</summary>
public sealed record PersonalKeyItem
{
    /// <summary>The key to revoke it with.</summary>
    /// <example>0193a6f2-2222-7d2e-9b10-5f3c2a1e8d49</example>
    public required Guid PersonalKeyId { get; init; }

    /// <summary>The user it belongs to.</summary>
    /// <example>0193a6f2-1111-7d2e-9b10-5f3c2a1e8d49</example>
    public required string UserId { get; init; }

    /// <summary>The name of the user, if known.</summary>
    /// <example>Ada Lovelace</example>
    public required string? UserName { get; init; }

    /// <summary>The name the user gave it.</summary>
    /// <example>Factory</example>
    public required string Name { get; init; }

    /// <summary>The start of the secret, to recognise it.</summary>
    /// <example>mod_pk_ab</example>
    public required string Prefix { get; init; }

    /// <summary>The permission groups it has.</summary>
    /// <example>["read"]</example>
    public required IReadOnlyList<string> PermissionGroups { get; init; }

    /// <summary>The tenants it works in.</summary>
    /// <example>["Acme"]</example>
    public required IReadOnlyList<string> TenantNames { get; init; }

    /// <summary>The units it works in, with everything below them; empty: not limited to units.</summary>
    /// <example>["Core"]</example>
    public required IReadOnlyList<string> UnitNames { get; init; }

    /// <summary>When it stops working.</summary>
    /// <example>2027-12-01T09:00:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>When it last worked, a minute exact; empty when never.</summary>
    /// <example>2026-12-02T16:05:00+00:00</example>
    public required DateTimeOffset? LastUsedAt { get; init; }
}

/// <summary>A personal key to make.</summary>
public sealed record CreatePersonalKeyRequest
{
    /// <summary>What the user calls it, at most 100 characters.</summary>
    /// <example>Factory</example>
    [Required]
    public required string Name { get; init; }

    /// <summary>When it stops working.</summary>
    /// <example>2027-03-01T09:00:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>What it may use: at least one of the permission groups the options list.</summary>
    /// <example>["read"]</example>
    public required IReadOnlyList<string> PermissionGroups { get; init; }

    /// <summary>The units it works in, with everything below them; empty: not limited to units.</summary>
    /// <example>["0193a6f2-3333-7d2e-9b10-5f3c2a1e8d49"]</example>
    public IReadOnlyList<Guid>? UnitIds { get; init; }
}

/// <summary>The new expiry of a duplicated key; the name, groups, tenants and units stay.</summary>
public sealed record DuplicatePersonalKeyRequest
{
    /// <summary>When the copy stops working.</summary>
    /// <example>2027-03-01T09:00:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }
}

/// <summary>A new key; the only moment its secret is shown.</summary>
public sealed record CreatedPersonalKeyResponse
{
    /// <summary>The key to revoke it with.</summary>
    /// <example>0193a6f2-2222-7d2e-9b10-5f3c2a1e8d49</example>
    public required Guid PersonalKeyId { get; init; }

    /// <summary>The name the user gave it.</summary>
    /// <example>Factory</example>
    public required string Name { get; init; }

    /// <summary>The secret to send as a bearer token. Never shown again.</summary>
    /// <example>mod_pk_ab12</example>
    public required string Secret { get; init; }

    /// <summary>When it stops working.</summary>
    /// <example>2027-03-01T09:00:00+00:00</example>
    public required DateTimeOffset ExpiresAt { get; init; }
}

/// <summary>What the own key form may offer.</summary>
public sealed record PersonalKeyOptionsResponse
{
    /// <summary>The permission groups a key may have.</summary>
    /// <example>["read"]</example>
    public required IReadOnlyList<string> PermissionGroups { get; init; }

    /// <summary>How many days a key may work at most.</summary>
    /// <example>365</example>
    public required int MaximumLifetimeDays { get; init; }

    /// <summary>The units a key may be limited to; empty when the app has no units.</summary>
    public required IReadOnlyList<PersonalKeyUnitOption> Units { get; init; }
}

/// <summary>A unit a key may be limited to.</summary>
public sealed record PersonalKeyUnitOption
{
    /// <summary>The unit.</summary>
    /// <example>0193a6f2-3333-7d2e-9b10-5f3c2a1e8d49</example>
    public required Guid UnitId { get; init; }

    /// <summary>Its name.</summary>
    /// <example>Core</example>
    public required string Name { get; init; }
}

/// <summary>Whose connections of an application to end.</summary>
public sealed record EndConnectionsRequest
{
    /// <summary>The client ID of the application.</summary>
    /// <example>reporting</example>
    [Required]
    public required string ClientId { get; init; }

    /// <summary>Only those of this user; empty: of every user the caller may manage.</summary>
    /// <example>0193a6f2-1111-7d2e-9b10-5f3c2a1e8d49</example>
    public string? UserId { get; init; }
}

/// <summary>What ending did.</summary>
public sealed record EndedConnectionsResponse
{
    /// <summary>The number of connections that ended.</summary>
    /// <example>3</example>
    public required int Ended { get; init; }
}

/// <summary>Which AI products may connect, and where each value was set.</summary>
public sealed record McpClientSettingsResponse
{
    /// <summary>Which products may connect.</summary>
    /// <example>VerifiedOnly</example>
    public required McpClientPolicy Policy { get; init; }

    /// <summary>Where the policy was set.</summary>
    public required SettingOrigin PolicyOrigin { get; init; }

    /// <summary>The client IDs on the allow-list.</summary>
    /// <example>["https://claude.ai/oauth/claude-code-client-metadata"]</example>
    public required IReadOnlyList<string> VerifiedClients { get; init; }

    /// <summary>Where the allow-list was set.</summary>
    public required SettingOrigin VerifiedClientsOrigin { get; init; }

    /// <summary>With the policy for named products: which ones.</summary>
    /// <example>["https://claude.ai/oauth/claude-code-client-metadata"]</example>
    public required IReadOnlyList<string> NamedClients { get; init; }

    /// <summary>Where the named products were set.</summary>
    public required SettingOrigin NamedClientsOrigin { get; init; }
}

/// <summary>Which AI products may connect. A field that is null follows the level above again.</summary>
public sealed record ChangeMcpClientSettingsRequest
{
    /// <summary>Which products may connect.</summary>
    /// <example>VerifiedOnly</example>
    public McpClientPolicy? Policy { get; init; }

    /// <summary>The client IDs on the allow-list.</summary>
    /// <example>["https://claude.ai/oauth/claude-code-client-metadata"]</example>
    public IReadOnlyList<string>? VerifiedClients { get; init; }

    /// <summary>With the policy for named products: which ones.</summary>
    /// <example>["https://claude.ai/oauth/claude-code-client-metadata"]</example>
    public IReadOnlyList<string>? NamedClients { get; init; }
}
