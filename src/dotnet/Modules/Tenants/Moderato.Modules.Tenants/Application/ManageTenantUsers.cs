using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Tenants.Application;

// The users of one tenant for the platform: in a scope of that tenant, also when it is suspended.
internal sealed class ManageTenantUsers(
    ITenantStore tenants,
    ITenantScopes scopes,
    IAuditScopeFactory audits
)
{
    public Task<Result<PagedResult<UserListItem>, TenantUsersError>> SearchAsync(
        TenantId tenantId,
        UsersQuery query,
        CancellationToken cancellationToken) =>
        InTenantAsync<PagedResult<UserListItem>>(
            tenantId,
            async users => await users.SearchAsync(query, cancellationToken).ConfigureAwait(false),
            cancellationToken);

    public async Task<Result<TenantUsersError>> DisableAsync(
        TenantId tenantId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.user-disabled");

        return await SwitchAsync(
            tenantId,
            users => users.DisableAsync(userId, cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<TenantUsersError>> EnableAsync(
        TenantId tenantId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.tenants.user-enabled");

        return await SwitchAsync(
            tenantId,
            users => users.EnableAsync(userId, cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<TenantUsersError>> SwitchAsync(
        TenantId tenantId,
        Func<ITenantUsers, Task<Result<SwitchTenantUserError>>> change,
        CancellationToken cancellationToken)
    {
        var switched = await InTenantAsync<Success>(
            tenantId,
            async users =>
            {
                var changed = await change(users).ConfigureAwait(false);
                return changed.IsSuccess ? new Success() : changed.Failure;
            },
            cancellationToken).ConfigureAwait(false);
        return switched.IsSuccess ? new Success() : switched.Failure;
    }

    private async Task<Result<T, TenantUsersError>> InTenantAsync<T>(
        TenantId tenantId,
        Func<ITenantUsers, Task<Result<T, TenantUsersError>>> work,
        CancellationToken cancellationToken)
        where T : notnull
    {
        if (await tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false) is not { } tenant)
            return new TenantNotFoundError(tenantId);

        var scope = scopes.Open(new TenantInfo(tenant.Id, tenant.Slug, tenant.Name) { Status = tenant.Status });
        await using (scope.ConfigureAwait(false))
        {
            return scope.ServiceProvider.GetService<ITenantUsers>() is { } users
                ? await work(users).ConfigureAwait(false)
                : new TenantUsersNotSupportedError();
        }
    }
}
