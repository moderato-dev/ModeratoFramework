namespace Moderato.Modules.Identity.Infrastructure;

// One open link per address and tenant. Accepting or withdrawing deletes the row, sending again replaces the hash: a
// link without a row is refused, whatever the reason.
internal sealed class Invitation
{
    private const char Separator = '\n';

    public Guid Id { get; init; }

    public required string Email { get; init; }

    // A concurrency token: of two sign-ins with one link, or one next to a new link, only the first saves.
    public required string TokenHash { get; set; }

    public required string RoleList { get; init; }

    public Guid? UnitId { get; init; }

    public DateTimeOffset InvitedAt { get; init; }

    public DateTimeOffset SentAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public IReadOnlyList<string> Roles => ToRoles(RoleList);

    public static IReadOnlyList<string> ToRoles(string list) =>
        list.Split(Separator, StringSplitOptions.RemoveEmptyEntries);

    public static string ToList(IEnumerable<string> roles) => string.Join(Separator, roles);
}
