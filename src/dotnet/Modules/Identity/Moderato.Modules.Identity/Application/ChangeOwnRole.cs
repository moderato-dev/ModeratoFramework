using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ChangeOwnRole(
    RoleCatalog catalog,
    IRoleStore roles,
    ReadRoles reader,
    TimeProvider time,
    IAuditScopeFactory audits
)
{
    public async Task<Result<RoleResponse, RoleError>> CreateAsync(
        SaveRoleRequest request,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-created");

        if (await RefusalAsync(request.Name, request.Permissions, cancellationToken) is { } refusal)
            return refusal;

        var role = Role.Own(request.Name, request.Description, request.Permissions, time);
        return await SaveAsync(role, cancellationToken);
    }

    public async Task<Result<RoleResponse, RoleError>> CopyAsync(
        string key,
        CopyRoleRequest request,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-copied");

        if (await catalog.FindAsync(key, cancellationToken) is not { } source)
            return new RoleNotFoundError(key);

        if (await RefusalAsync(request.Name, source.Permissions, cancellationToken) is { } refusal)
            return refusal;

        var role = Role.Own(request.Name, source.Stored?.Description, source.Permissions, time);
        return await SaveAsync(role, cancellationToken);
    }

    public async Task<Result<RoleResponse, RoleError>> EditAsync(
        string key,
        SaveRoleRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-edited");

        if (await catalog.FindAsync(key, cancellationToken) is not { } entry)
            return new RoleNotFoundError(key);

        if (entry is not { IsStatic: false, Stored: { } role })
            return new StaticRoleReadOnlyError(key);

        if (role.Version != expectedVersion)
            return new StaleVersionError(expectedVersion, role.Version);

        string[] added = [.. request.Permissions.Except(role.Permissions, StringComparer.Ordinal)];
        if (await RefusalAsync(request.Name, added, cancellationToken) is { } refusal)
            return refusal;

        role.Edit(request.Name, request.Description, request.Permissions);
        return await SaveAsync(role, cancellationToken);
    }

    public async Task<Result<RoleError>> DeleteAsync(string key, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-deleted");

        if (await catalog.FindAsync(key, cancellationToken) is not { } entry)
            return new RoleNotFoundError(key);

        if (entry is not { IsStatic: false, Stored: { } role })
            return new StaticRoleReadOnlyError(key);

        var deleted = await roles.DeleteAsync(role, cancellationToken);
        return deleted.IsFailure ? deleted.Failure : new Success();
    }

    private async Task<RoleError?> RefusalAsync(
        string name,
        IReadOnlyList<string> newPermissions,
        CancellationToken cancellationToken)
    {
        if (!Role.IsValidName(name))
            return new InvalidRoleNameError();

        if (catalog.IsNameOfStaticRole(name))
            return new RoleNameTakenError(name);

        if (catalog.Unknown(newPermissions) is { Count: > 0 } unknown)
            return new UnknownPermissionsError(unknown);

        return await catalog.NotHeldAsync(newPermissions, catalog.HasInheritedOwnRoles, cancellationToken)
            is { Count: > 0 } missing
            ? (RoleError?)new PermissionsNotHeldError(missing)
            : null;
    }

    private async Task<Result<RoleResponse, RoleError>> SaveAsync(Role role, CancellationToken cancellationToken)
    {
        var saved = await roles.SaveAsync(role, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        var response = await reader.GetAsync(role.Key, cancellationToken);
        return response.IsSuccess ? response.Value : response.Failure;
    }
}
