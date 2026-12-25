using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.AuthorizationServer.Management;

internal sealed record ApplicationItem
{
    public required string ClientId { get; init; }

    public required string? DisplayName { get; init; }

    public required ApplicationKind Kind { get; init; }

    public required bool IsVerified { get; init; }

    public required int Connections { get; init; }
}

internal sealed record ConnectionItem
{
    public required Guid ConnectionId { get; init; }

    public required string UserId { get; init; }

    public required string? UserName { get; init; }

    public required string ClientId { get; init; }

    public required string? DisplayName { get; init; }

    public required bool IsVerified { get; init; }

    public required IReadOnlyList<string> PermissionGroups { get; init; }

    public required string? TenantName { get; init; }

    public required DateTimeOffset ConnectedAt { get; init; }
}

internal sealed record PersonalKeyItem
{
    public required Guid PersonalKeyId { get; init; }

    public required string UserId { get; init; }

    public required string? UserName { get; init; }

    public required string Name { get; init; }

    public required string Prefix { get; init; }

    public required IReadOnlyList<string> PermissionGroups { get; init; }

    public required IReadOnlyList<string> TenantNames { get; init; }

    public required DateTimeOffset ExpiresAt { get; init; }

    public required DateTimeOffset? LastUsedAt { get; init; }
}

internal sealed record EndConnectionsRequest
{
    [Required]
    public required string ClientId { get; init; }

    public string? UserId { get; init; }
}

internal sealed record EndedConnectionsResponse
{
    public required int Ended { get; init; }
}

internal sealed record McpClientSettingsResponse
{
    public required McpClientPolicy Policy { get; init; }

    public required SettingOrigin PolicyOrigin { get; init; }

    public required IReadOnlyList<string> VerifiedClients { get; init; }

    public required SettingOrigin VerifiedClientsOrigin { get; init; }

    public required IReadOnlyList<string> NamedClients { get; init; }

    public required SettingOrigin NamedClientsOrigin { get; init; }
}

// A field that is null follows the level above again.
internal sealed record ChangeMcpClientSettingsRequest
{
    public McpClientPolicy? Policy { get; init; }

    public IReadOnlyList<string>? VerifiedClients { get; init; }

    public IReadOnlyList<string>? NamedClients { get; init; }
}
