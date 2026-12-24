namespace Moderato.Modules.Identity;

internal sealed class AppUserRoleRow
{
    public required Guid UserId { get; init; }

    public required string Role { get; init; }
}
