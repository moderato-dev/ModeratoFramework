using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity;

/// <summary>The app's choices for roles managed in the app (<see cref="IdentityModuleBuilder.ManageRoles"/>).</summary>
public sealed class ManagedRolesBuilder
{
    private const int HighestLimit = 1000;

    internal ManagedRolesBuilder()
    {
    }

    internal ManagedRoles Settings { get; private set; } = new();

    internal Action<IServiceCollection>? Units { get; private set; }

    /// <summary>Administrators can make own roles from the app's permissions, and copy a static role to one. Without
    /// this line the app has static roles only, and no endpoints for own ones.</summary>
    /// <param name="levels">Where an own role can be given.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="levels"/> is none.</exception>
    public ManagedRolesBuilder AllowOwnRoles(RoleLevels levels)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(levels, RoleLevels.None);
        Settings = Settings with { OwnRoleLevels = levels };
        return this;
    }

    /// <summary>The units roles can be given on (scoped); required when a role has
    /// <see cref="RoleLevels.Unit"/>.</summary>
    /// <typeparam name="TUnits">Knows which units exist.</typeparam>
    public ManagedRolesBuilder UseUnits<TUnits>()
        where TUnits : class, IRoleUnits
    {
        Units = services => services.AddScoped<IRoleUnits, TUnits>();
        return this;
    }

    /// <summary>The static role of a tenant admin. A tenant always keeps at least one enabled user with this role, and
    /// it cannot be switched off. Required with users per tenant.</summary>
    /// <param name="role">The role of <c>AddRole(role, RoleLevels.Tenant, permissions)</c>.</param>
    public ManagedRolesBuilder UseTenantAdminRole(string role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        Settings = Settings with { TenantAdminRole = role };
        return this;
    }

    /// <summary>The most roles one user can have directly on one level. Default 500, at most 1,000
    /// (ADR-0061).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not 1 to 1,000.</exception>
    public ManagedRolesBuilder LimitRolesPerUser(int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximum, HighestLimit);
        Settings = Settings with { MaxRolesPerUser = maximum };
        return this;
    }
}

internal sealed record ManagedRoles
{
    public RoleLevels OwnRoleLevels { get; init; }

    public string? TenantAdminRole { get; init; }

    public int MaxRolesPerUser { get; init; } = 500;

    public bool HasOwnRoles => OwnRoleLevels != RoleLevels.None;
}
