using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Infrastructure.Database;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.AccountMail;

// Who can invite decides who gets in: a person does it, never an AI client.
[OnlyInApp]
internal sealed class ManageInvitations(
    IdentityModuleDbContext db,
    IMail mail,
    InvitationRoles roles,
    RoleCatalog catalog,
    UserReach reach,
    ICurrentUser currentUser,
    TimeProvider time,
    IOptions<MailOptions> mailOptions,
    IOptions<InvitationOptions> options,
    IServiceProvider services,
    IAuditScopeFactory audits
)
{
    public const string PagePath = "/account/accept-invitation";

    public async Task<PagedResult<InvitationItem>> ListAsync(PageRequest page, CancellationToken cancellationToken)
    {
        var units = await reach.GetAsync(IdentityPermissions.UsersInvite, cancellationToken);
        var found = await db.Invitations.AsNoTracking()
            .WhereIf(units is not null, row => row.UnitId != null && units!.Contains(row.UnitId.Value))
            .OrderByDescending(row => row.SentAt)
            .ThenBy(row => row.Id)
            .ToPagedResultAsync(
                page,
                row => new { row.Id, row.Email, row.RoleList, row.UnitId, row.InvitedAt, row.SentAt, row.ExpiresAt },
                cancellationToken);
        var names = (await catalog.GetAllAsync(cancellationToken)).ToDictionary(
            role => role.Key,
            role => role.Name,
            StringComparer.Ordinal);
        var tree = services.GetService<IUnitTree>() is { } stored ? await stored.GetAsync(cancellationToken) : null;
        var now = time.GetUtcNow();
        return PagedResult.Create<InvitationItem>(
            [
                .. found.Items.Select(row => new InvitationItem
                {
                    InvitationId = row.Id,
                    Email = row.Email,
                    Roles =
                    [
                        .. Invitation.ToRoles(row.RoleList).Select(
                            role => new RoleOption { Role = role, Name = names.GetValueOrDefault(role, role) }),
                    ],
                    UnitId = row.UnitId,
                    UnitName = row.UnitId is { } unit ? tree?.Find(UnitId.From(unit))?.Name : null,
                    InvitedAt = row.InvitedAt,
                    SentAt = row.SentAt,
                    ExpiresAt = row.ExpiresAt,
                    IsExpired = row.ExpiresAt <= now,
                }),
            ],
            page,
            found.TotalItems);
    }

    public async Task<InvitationChoicesResponse> GetChoicesAsync(CancellationToken cancellationToken) => new()
    {
        IsEverywhere = await reach.GetHeldAsync(IdentityPermissions.UsersInvite, cancellationToken) is null,
        Roles = await roles.GetChoicesAsync(cancellationToken),
    };

    public async Task<Result<InvitationError>> InviteAsync(
        InviteUserRequest request,
        HttpRequest http,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.invitation-sent");

        if (!EmailAddress.TryParse(request.Email, out var email))
            return new InvalidInvitationEmailError();

        string[] given = [.. request.Roles.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        var allowed = await roles.CheckAsync(given, request.UnitId, cancellationToken);
        if (allowed.IsFailure)
            return allowed;

        var normalized = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(
            user => user.NormalizedEmail == normalized || user.NormalizedUserName == normalized,
            cancellationToken))
        {
            return new AlreadyUserError();
        }

        if (await db.Invitations.AnyAsync(row => row.Email == email, cancellationToken))
            return new AlreadyInvitedError();

        var now = time.GetUtcNow();
        var token = InvitationToken.Create();
        var invitation = new Invitation
        {
            Id = Guid.CreateVersion7(now),
            Email = email,
            TokenHash = InvitationToken.HashOf(token),
            RoleList = Invitation.ToList(given),
            UnitId = request.UnitId,
            InvitedAt = now,
            SentAt = now,
            ExpiresAt = now + options.Value.LinksExpireAfter,
        };
        db.Invitations.Add(invitation);
        await QueueMailAsync(invitation, token, http, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new Success();
        }
        catch (DbUpdateException exception) when (IdentityAppUserStore.IsDuplicate(exception))
        {
            return new AlreadyInvitedError();
        }
    }

    // The old link stops: its hash is gone.
    public async Task<Result<InvitationError>> SendAgainAsync(
        Guid id,
        HttpRequest http,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.invitation-sent-again");

        if (await FindAsync(id, cancellationToken) is not { } invitation)
            return new InvitationNotFoundError(id);

        var allowed = await roles.CheckAsync(invitation.Roles, invitation.UnitId, cancellationToken);
        if (allowed.IsFailure)
            return allowed;

        var token = InvitationToken.Create();
        invitation.TokenHash = InvitationToken.HashOf(token);
        invitation.SentAt = time.GetUtcNow();
        invitation.ExpiresAt = invitation.SentAt + options.Value.LinksExpireAfter;
        await QueueMailAsync(invitation, token, http, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ConcurrencyConflictError();
        }
    }

    public async Task<Result<WithdrawInvitationError>> WithdrawAsync(Guid id, CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.invitation-withdrawn");

        if (await FindAsync(id, cancellationToken) is not { } invitation)
            return new InvitationNotFoundError(id);

        db.Invitations.Remove(invitation);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ConcurrencyConflictError();
        }
    }

    private async Task<Invitation?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var units = await reach.GetAsync(IdentityPermissions.UsersInvite, cancellationToken);
        return await db.Invitations.SingleOrDefaultAsync(row => row.Id == id, cancellationToken) is { } invitation
            && (units is null || (invitation.UnitId is { } unit && units.Contains(unit)))
                ? invitation
                : null;
    }

    private async Task QueueMailAsync(
        Invitation invitation,
        string token,
        HttpRequest http,
        CancellationToken cancellationToken)
    {
        var tenant = services.GetService<ITenantContext>()?.TenantId;
        var app = AccountLinks.AppUrlOf(mailOptions.Value);
        var page = tenant is not null && services.GetService<ITenantLinks>() is { } links
            ? await links.UriOfAsync(tenant.Value, app, PagePath, cancellationToken)
            : AccountLinks.In(http, app, PagePath);
        var organisation = tenant is not null && services.GetService<ITenantCatalog>() is { } tenants
            ? (await tenants.FindAsync(tenant.Value, cancellationToken))?.Name
            : null;
        var culture = CultureInfo.CurrentUICulture;
        // After the #: a browser sends it to no server, so it is in no request log.
        var link = $"{page.AbsoluteUri}#{token}";
        var builder = mail.To(new MailRecipient("invitation", invitation.Id.ToString(), invitation.Email))
            .UseTemplate(new InvitationMail(
                await InviterAsync(cancellationToken),
                organisation ?? mailOptions.Value.AppName,
                link,
                invitation.ExpiresAt.UtcDateTime.ToString("f", culture) + " UTC"));
        if (culture.Name.Length > 0)
            builder.InLanguage(culture.TwoLetterISOLanguageName);

        builder.Queue();
    }

    private async Task<string> InviterAsync(CancellationToken cancellationToken) =>
        Guid.TryParse(currentUser.UserId, out var id)
        && await db.Users.IgnoreQueryFilters()
            .Where(user => user.Id == id)
            .Select(user => user.DisplayName)
            .SingleOrDefaultAsync(cancellationToken) is { Length: > 0 } name
                ? name
                : mailOptions.Value.AppName;
}
