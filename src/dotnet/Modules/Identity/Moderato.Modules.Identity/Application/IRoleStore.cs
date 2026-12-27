using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Domain;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal interface IRoleStore
{
    Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken cancellationToken);

    Task<Role?> FindAsync(string key, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, int>> CountUsersAsync(CancellationToken cancellationToken);

    Task<int> CountUsersWithoutAsync(string key, CancellationToken cancellationToken);

    Task<Result<SaveRoleError>> SaveAsync(Role role, CancellationToken cancellationToken);

    // Saves the role and gives it to every user without it, when their number is still the confirmed one.
    Task<Result<SaveRoleError>> SaveForEveryUserAsync(
        Role role,
        int confirmedUsers,
        CancellationToken cancellationToken);

    // Its users lose it in the same transaction.
    Task<Result<SaveRoleError>> DeleteAsync(Role role, CancellationToken cancellationToken);
}

internal interface IUserStore
{
    // Units: only the users with a role on one of them; null: all users.
    Task<PagedResult<UserListItem>> SearchAsync(
        UsersQuery query,
        IReadOnlyCollection<Guid>? units,
        CancellationToken cancellationToken);

    // Null: no such user.
    Task<bool?> IsEnabledAsync(Guid userId, CancellationToken cancellationToken);

    Task<UserAccount?> FindAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<SaveUserError>> RenameAsync(Guid userId, string displayName, CancellationToken cancellationToken);

    Task<Result<SaveUserError>> SetEnabledAsync(Guid userId, bool isEnabled, CancellationToken cancellationToken);
}

internal interface IUserSessionReadStore
{
    // The last sign-in first; null: open and ended ones.
    Task<PagedResult<UserSessionItem>> ListAsync(
        Guid userId,
        bool? isOpen,
        PageRequest page,
        CancellationToken cancellationToken);

    // Records it when a session was open.
    Task EndAsync(EndedSessions ended, CancellationToken cancellationToken);
}

// No session: every one of the user; IsCurrentKept: except the one of this request.
internal sealed record EndedSessions(Guid UserId, string AuditKey)
{
    public Guid? SessionId { get; init; }

    public bool IsCurrentKept { get; init; }
}

internal interface IOneTimePasswords
{
    // Replaces the password and ends every session; the text is kept nowhere.
    Task<Result<string, SaveUserError>> SetAsync(Guid userId, CancellationToken cancellationToken);
}

internal interface INamedAdminStore
{
    // Null: nobody is named, or the tenant has an admin already.
    Task<string?> FindEmailAsync(CancellationToken cancellationToken);

    Task SaveAsync(string email, CancellationToken cancellationToken);
}

internal interface IRoleAssignmentStore
{
    // Null: no such user.
    Task<IReadOnlyList<(string Role, Guid? UnitId)>?> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<SaveAssignmentError>> AssignAsync(
        Guid userId,
        string role,
        Guid? unitId,
        CancellationToken cancellationToken);

    Task<Result<SaveAssignmentError>> RemoveAsync(
        Guid userId,
        string role,
        Guid? unitId,
        CancellationToken cancellationToken);
}
