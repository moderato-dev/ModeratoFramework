namespace Moderato.Modules.Identity.Infrastructure.Database;

internal sealed class AppUserRoleRow
{
    public Guid Id { get; init; }

    public required Guid UserId { get; init; }

    public required string Role { get; init; }

    // Null: the level of the user itself, its tenant or the whole app.
    public Guid? UnitId { get; init; }
}
