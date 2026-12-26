using Moderato.Modules.Identity.Infrastructure.Database;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.AccountMail;

internal sealed class AppUserInvitations(
    IdentityModuleDbContext db,
    IAuditScopeFactory audit,
    ManagedRoles settings,
    TimeProvider time,
    IOptions<InvitationOptions> options
) : IAppUserInvitations
{
    public async ValueTask<bool> CanAcceptAsync(string token, ClaimsPrincipal signIn, CancellationToken ct) =>
        await FindAsync(token, signIn, ct) is not null;

    public async ValueTask<bool> AcceptAsync(
        string token,
        ClaimsPrincipal signIn,
        UserLoginInfo login,
        string displayName,
        AppUser? user,
        CancellationToken ct)
    {
        if (user is { IsEnabled: false } || await FindAsync(token, signIn, ct) is not { } invitation)
            return false;

        var id = user?.Id ?? AppUserId.New(time);
        if (user is null)
            IdentityAppUserStore.Add(db, new AppUser(id, displayName), login);
        else
            (await db.Users.SingleAsync(row => row.Id == id.Value, ct)).ConcurrencyStamp = Guid.NewGuid().ToString();

        if (!await AddRolesAsync(id, invitation, ct))
        {
            db.ChangeTracker.Clear();
            return false;
        }

        db.Invitations.Remove(invitation);
        using var action = audit.Begin("audit.identity.invitation-accepted", category: AuditCategory.Security);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception is DbUpdateConcurrencyException || IdentityAppUserStore.IsDuplicate(exception))
        {
            // Another sign-in used the link first.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private async Task<Invitation?> FindAsync(string token, ClaimsPrincipal signIn, CancellationToken ct)
    {
        var hash = InvitationToken.HashOf(token);
        var now = time.GetUtcNow();
        if (await db.Invitations.SingleOrDefaultAsync(row => row.TokenHash == hash && row.ExpiresAt > now, ct)
            is not { } invitation)
            return null;

        return options.Value.AcceptedBy == InvitationAcceptance.AnyoneWithLink
            || (ProviderProfile.Of(signIn) is { IsEmailVerified: true, Email: { } email }
                && EmailAddress.IsSame(invitation.Email, email))
                ? invitation
                : null;
    }

    private async Task<bool> AddRolesAsync(AppUserId user, Invitation invitation, CancellationToken ct)
    {
        var stored = await db.AppUserRoles
            .Where(row => row.UserId == user.Value && (row.UnitId == null) == (invitation.UnitId == null))
            .ToListAsync(ct);
        var missing = invitation.Roles
            .Except(
                stored.Where(row => row.UnitId == invitation.UnitId).Select(row => row.Role),
                StringComparer.Ordinal)
            .ToList();
        if (stored.Count + missing.Count > settings.MaxRolesPerUser)
            return false;

        db.AppUserRoles.AddRange(missing.Select(
            role => new AppUserRoleRow { UserId = user.Value, Role = role, UnitId = invitation.UnitId }));
        // As giving the role: the tenant has an admin now.
        if (invitation.UnitId is null && settings.TenantAdminRole is { } admin && missing.Contains(admin)
            && db is PerTenantIdentityModuleDbContext perTenant)
        {
            perTenant.NamedTenantAdmins.RemoveRange(await perTenant.NamedTenantAdmins.ToListAsync(ct));
        }

        return true;
    }
}
