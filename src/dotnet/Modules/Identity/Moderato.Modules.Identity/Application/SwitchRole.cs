using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

// Off or on for a static role; default or not for every role.
internal sealed class SwitchRole(
    RoleCatalog catalog,
    IRoleStore roles,
    ManagedRoles settings,
    ReadRoles reader,
    TimeProvider time,
    IAuditScopeFactory audits
)
{
    public async Task<Result<RoleResponse, RoleError>> DisableAsync(string key, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-disabled");

        return await ChangeAsync(
            key,
            entry => Task.FromResult(entry switch
            {
                { IsStatic: false } => new RoleNotStaticError(key),
                _ when catalog.Level == RoleLevels.Tenant && key == settings.TenantAdminRole =>
                    new LastTenantAdminError(),
                _ => (RoleError?)null,
            }),
            role => role.Disable(),
            cancellationToken);
    }

    public async Task<Result<RoleResponse, RoleError>> EnableAsync(string key, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-enabled");

        return await ChangeAsync(
            key,
            async entry => entry.IsStatic
                ? await NotHeldAsync(entry, cancellationToken)
                : new RoleNotStaticError(key),
            role => role.Enable(),
            cancellationToken);
    }

    public async Task<Result<RoleResponse, RoleError>> MakeNotDefaultAsync(
        string key,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-made-not-default");

        return await ChangeAsync(
            key,
            _ => Task.FromResult<RoleError?>(null),
            role => role.MakeNotDefault(),
            cancellationToken);
    }

    public async Task<Result<RoleResponse, RoleError>> MakeDefaultAsync(
        string key,
        int confirmedUsers,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.role-made-default");

        if (await catalog.FindAsync(key, cancellationToken) is not { } entry)
            return new RoleNotFoundError(key);

        if (entry.IsDisabled)
            return new RoleDisabledError(key);

        if (!entry.Levels.HasFlag(catalog.Level))
            return new RoleLevelError(key);

        if (await NotHeldAsync(entry, cancellationToken) is { } refusal)
            return refusal;

        if (entry.Stored is not { IsDefault: true })
        {
            var role = entry.Stored ?? Role.OfStatic(key, time);
            role.MakeDefault();
            var saved = await roles.SaveForEveryUserAsync(role, confirmedUsers, cancellationToken);
            if (saved.IsFailure)
                return saved.Failure;
        }

        return await RespondAsync(key, cancellationToken);
    }

    private async Task<Result<RoleResponse, RoleError>> ChangeAsync(
        string key,
        Func<RoleEntry, Task<RoleError?>> refuse,
        Action<Role> change,
        CancellationToken cancellationToken)
    {
        if (await catalog.FindAsync(key, cancellationToken) is not { } entry)
            return new RoleNotFoundError(key);

        if (await refuse(entry) is { } refusal)
            return refusal;

        var role = entry.Stored ?? Role.OfStatic(key, time);
        var before = (role.IsDisabled, role.IsDefault);
        change(role);
        if (before != (role.IsDisabled, role.IsDefault))
        {
            var saved = await roles.SaveAsync(role, cancellationToken);
            if (saved.IsFailure)
                return saved.Failure;
        }

        return await RespondAsync(key, cancellationToken);
    }

    private async Task<RoleError?> NotHeldAsync(RoleEntry entry, CancellationToken cancellationToken) =>
        await catalog.NotHeldAsync(entry.Permissions, entry.IsInherited, cancellationToken) is { Count: > 0 } missing
            ? (RoleError?)new PermissionsNotHeldError(missing)
            : null;

    private async Task<Result<RoleResponse, RoleError>> RespondAsync(string key, CancellationToken cancellationToken)
    {
        var response = await reader.GetAsync(key, cancellationToken);
        return response.IsSuccess ? response.Value : response.Failure;
    }
}
