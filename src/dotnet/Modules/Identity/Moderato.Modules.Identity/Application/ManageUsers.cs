using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ManageUsers(
    IUserStore users,
    IRoleAssignmentStore assignments,
    IRolePermissions permissions,
    RoleCatalog catalog
)
{
    public Task<Result<SwitchUserError>> DisableAsync(AppUserId userId, CancellationToken cancellationToken) =>
        SwitchAsync(userId.Value, isEnabled: false, cancellationToken);

    public Task<Result<SwitchUserError>> EnableAsync(AppUserId userId, CancellationToken cancellationToken) =>
        SwitchAsync(userId.Value, isEnabled: true, cancellationToken);

    // As with roles: nobody decides over permissions that they do not have themselves.
    private async Task<Result<SwitchUserError>> SwitchAsync(
        Guid userId,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        if (await users.IsEnabledAsync(userId, cancellationToken) is not { } current
            || await assignments.GetAsync(userId, cancellationToken) is not { } roles)
        {
            return (SwitchUserError)new UserNotFoundError(userId);
        }

        var held = await permissions.GetAsync(roles.Select(role => role.Role).Distinct(), cancellationToken);
        if (catalog.NotHeld(held) is { Count: > 0 } missing)
            return (SwitchUserError)new PermissionsNotHeldError(missing);

        if (current == isEnabled)
            return new Success();

        var saved = await users.SetEnabledAsync(userId, isEnabled, cancellationToken);
        return saved.IsFailure ? (SwitchUserError)saved.Error : new Success();
    }
}
