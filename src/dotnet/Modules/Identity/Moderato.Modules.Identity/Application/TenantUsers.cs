using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class TenantUsers(
    IUserStore users,
    ITenantContext tenant
) : ITenantUsers
{
    public Task<PagedResult<UserListItem>> SearchAsync(UsersQuery query, CancellationToken cancellationToken)
    {
        _ = tenant.RequiredTenantId;
        return users.SearchAsync(query, units: null, cancellationToken);
    }

    public Task<Result<SwitchTenantUserError>> DisableAsync(Guid appUserId, CancellationToken cancellationToken) =>
        SwitchAsync(appUserId, isEnabled: false, cancellationToken);

    public Task<Result<SwitchTenantUserError>> EnableAsync(Guid appUserId, CancellationToken cancellationToken) =>
        SwitchAsync(appUserId, isEnabled: true, cancellationToken);

    private async Task<Result<SwitchTenantUserError>> SwitchAsync(
        Guid appUserId,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        _ = tenant.RequiredTenantId;
        var current = await users.IsEnabledAsync(appUserId, cancellationToken);
        if (current is null)
            return new UserNotFoundError(appUserId);

        // Blocking again is a retry: ending the tokens of the user may have failed.
        if (isEnabled && current.Value)
            return new Success();

        var saved = await users.SetEnabledAsync(appUserId, isEnabled, cancellationToken);
        return saved.IsSuccess ? new Success() : Widened(saved.Error);
    }

    private static SwitchTenantUserError Widened(SaveUserError error) => error switch
    {
        UserNotFoundError e => e,
        LastTenantAdminError e => e,
        ConcurrencyConflictError e => e,
    };
}
