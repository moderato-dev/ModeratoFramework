using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Infrastructure.Database;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;

namespace Moderato.Modules.Identity.AccountMail;

// The page of the link. A person with a provider goes on to its sign-in; with local accounts the password is chosen
// here.
internal sealed class AcceptInvitations(
    IdentityModuleDbContext db,
    UserManager<IdentityModuleUser> users,
    KnownRoles known,
    TimeProvider time,
    IOptions<InvitationOptions> options,
    IOptions<IdentityOptions> identity,
    IOptions<BffOptions> bff,
    IServiceProvider services,
    IAuditScopeFactory audits
)
{
    public async Task<Result<OpenInvitationResponse, InvalidInvitationError>> OpenAsync(
        string token,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        if (await FindAsync(token, cancellationToken) is not { } found)
            return new InvalidInvitationError();

        var response = new OpenInvitationResponse
        {
            Email = found.Row.Email,
            TenantName = found.Tenant is { } id && services.GetService<ITenantCatalog>() is { } tenants
                ? (await tenants.FindAsync(id, cancellationToken))?.Name
                : null,
        };
        if (known.HasRoleClaims)
            return response with { PasswordRules = identity.Value.Password.ToRules() };

        InvitationSignIn.Keep(context, bff.Value, token);
        var home = Uri.EscapeDataString($"{context.Request.PathBase}/");
        var tenant = found.Tenant is { } named ? $"&tenant={named}" : "";
        return response with
        {
            SignInPath = $"{context.Request.PathBase}{BffDefaults.LoginPath}?returnUrl={home}{tenant}",
        };
    }

    // The account, its roles and the end of the link are one save: of two people with one link the second gets nothing.
    public async Task<Result<AcceptInvitationError>> AcceptAsync(
        AcceptInvitationRequest request,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.invitation-accepted");

        if (!known.HasRoleClaims
            || await FindAsync(request.Token, cancellationToken) is not { Tenant: null } found)
        {
            return new InvalidInvitationError();
        }

        var email = found.Row.Email;
        var normalized = users.NormalizeEmail(email);
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalized, cancellationToken))
            return new InvalidInvitationError();

        var account = new IdentityModuleUser(email)
        {
            DisplayName = request.DisplayName.Trim(),
            Email = email,
            EmailConfirmed = options.Value.AcceptedBy == InvitationAcceptance.OnlyInvitedAddress,
        };
        db.Invitations.Remove(found.Row);
        db.UserClaims.AddRange(found.Row.Roles.Select(role => new IdentityUserClaim<Guid>
        {
            UserId = account.Id,
            ClaimType = ClaimTypes.Role,
            ClaimValue = role,
        }));
        try
        {
            var created = await users.CreateAsync(account, request.NewPassword);
            if (created.Succeeded)
                return new Success();

            db.ChangeTracker.Clear();
            return created.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName))
                ? new InvalidInvitationError()
                : created.ToNewPasswordRefused();
        }
        catch (DbUpdateException exception)
            when (exception is DbUpdateConcurrencyException || IdentityAppUserStore.IsDuplicate(exception))
        {
            db.ChangeTracker.Clear();
            return new InvalidInvitationError();
        }
    }

    // The visitor is not signed in, so the request may name no tenant: the link does. A request that names another
    // one is refused.
    private async Task<FoundInvitation?> FindAsync(string token, CancellationToken cancellationToken)
    {
        var hash = InvitationToken.HashOf(token);
        var now = time.GetUtcNow();
        if (await db.Invitations.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.TokenHash == hash && row.ExpiresAt > now, cancellationToken)
            is not { } row)
            return null;

        var tenant = db is PerTenantIdentityModuleDbContext
            && db.Entry(row).Property<Guid?>(IdentityModuleTables.TenantIdColumn).CurrentValue is { } id
                ? TenantId.From(id)
                : (TenantId?)null;
        return services.GetService<ITenantContext>()?.TenantId is { } here && here != tenant
            ? null
            : new FoundInvitation(row, tenant);
    }

    private sealed record FoundInvitation(Invitation Row, TenantId? Tenant);
}
