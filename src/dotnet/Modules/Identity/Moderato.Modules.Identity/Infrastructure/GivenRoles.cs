using Moderato.Modules.Identity.Infrastructure.Database;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Identity.Application;

namespace Moderato.Modules.Identity.Infrastructure;

internal sealed class GivenRole
{
    public Guid UserId { get; init; }

    public required string Role { get; init; }

    public Guid? UnitId { get; init; }
}

internal static class GivenRoles
{
    // Local accounts have their roles as claims (#165); app users as rows, also those copied from a provider.
    public static IQueryable<GivenRole> RolesGiven(this IdentityModuleDbContext db, KnownRoles roles) =>
        roles.HasRoleClaims
            ? db.UserClaims.AsNoTracking()
                .Where(claim => claim.ClaimType == ClaimTypes.Role && claim.ClaimValue != null
                    && db.Users.Any(user => user.Id == claim.UserId))
                .Select(claim => new GivenRole { UserId = claim.UserId, Role = claim.ClaimValue!, UnitId = null })
            : db.AppUserRoles.AsNoTracking()
                .Select(row => new GivenRole { UserId = row.UserId, Role = row.Role, UnitId = row.UnitId });
}
