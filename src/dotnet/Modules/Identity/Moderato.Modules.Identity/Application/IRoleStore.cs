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
