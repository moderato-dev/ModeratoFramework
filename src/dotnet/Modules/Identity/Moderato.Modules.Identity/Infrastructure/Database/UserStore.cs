using Microsoft.EntityFrameworkCore;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UserStore(
    IdentityModuleDbContext db,
    KnownRoles roles,
    TimeProvider time,
    IServiceProvider services
) : IUserStore
{
    public Task<PagedResult<UserListItem>> SearchAsync(
        UsersQuery query,
        IReadOnlyCollection<Guid>? units,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var search = query.Search?.Trim();
        var users = db.Users.AsNoTracking()
            .Where(user => user.MergedIntoId == null)
            .WhereIf(!string.IsNullOrEmpty(search), user => user.DisplayName.Contains(search!))
            .WhereIf(query.IsEnabled is not null, user => user.IsEnabled == query.IsEnabled);
        if (units is not null || query.Role is not null)
        {
            var given = db.RolesGiven(roles)
                .WhereIf(
                    units is not null,
                    row => row.UnitId != null && EF.Parameter(units!).Contains(row.UnitId.Value))
                .WhereIf(query.Role is not null, row => row.Role == query.Role);
            users = users.Where(user => given.Any(row => row.UserId == user.Id));
        }

        users = query.LastSignIn switch
        {
            LastSignIn.In7Days => users.Where(user => user.LastSignInAt >= now.AddDays(-7)),
            LastSignIn.In30Days => users.Where(user => user.LastSignInAt >= now.AddDays(-30)),
            LastSignIn.NotIn90Days => users.Where(
                user => user.LastSignInAt == null || user.LastSignInAt < now.AddDays(-90)),
            LastSignIn.Never => users.Where(user => user.LastSignInAt == null),
            _ => users,
        };
        var sorted = query.Sort switch
        {
            UserSort.LastSignIn => users.OrderBy(user => user.LastSignInAt, query.Direction),
            _ => users.OrderBy(user => user.DisplayName, query.Direction),
        };
        return sorted.ThenBy(user => user.Id)
            .ToPagedResultAsync(
                query,
                user => new UserListItem
                {
                    AppUserId = user.Id,
                    DisplayName = user.DisplayName,
                    Email = user.Email,
                    UserName = user.UserName,
                    IsEnabled = user.IsEnabled,
                    LastSignInAt = user.LastSignInAt,
                },
                cancellationToken);
    }

    public Task<bool?> IsEnabledAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.Where(user => user.Id == userId && user.MergedIntoId == null)
            .Select(user => (bool?)user.IsEnabled)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<UserAccount?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await db.Users.AsNoTracking().SingleOrDefaultAsync(
            row => row.Id == userId && row.MergedIntoId == null,
            cancellationToken)
            is not { } user)
        {
            return null;
        }

        var logins = await db.UserLogins.AsNoTracking()
            .Where(login => login.UserId == userId)
            .OrderBy(login => login.LoginProvider)
            .Select(login => new UserAccountLogin(
                login.LoginProvider,
                login.ProviderKey,
                login.ProviderDisplayName))
            .ToListAsync(cancellationToken);
        return new UserAccount
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            UserName = user.UserName,
            Email = user.Email,
            IsEnabled = user.IsEnabled,
            HasPassword = user.PasswordHash is not null,
            HasOneTimePassword = user.HasOneTimePassword,
            HasTwoFactor = user.TwoFactorEnabled,
            Logins = logins,
            LastSignInAt = user.LastSignInAt,
            RolesSyncedAt = user.RolesSyncedAt,
        };
    }

    public Task<Result<SaveUserError>> RenameAsync(
        Guid userId,
        string displayName,
        CancellationToken cancellationToken) =>
        ChangeAsync(userId, user => user.DisplayName = displayName, cancellationToken);

    public async Task<Result<SaveUserError>> SetEnabledAsync(
        Guid userId,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        var saved = await ChangeAsync(userId, user => user.IsEnabled = isEnabled, cancellationToken);
        if (saved.IsSuccess && !isEnabled)
            await services.EndAccessAsync(AppUserId.From(userId), cancellationToken);

        return saved;
    }

    private async Task<Result<SaveUserError>> ChangeAsync(
        Guid userId,
        Action<IdentityModuleUser> change,
        CancellationToken cancellationToken)
    {
        if (await db.Users.SingleOrDefaultAsync(
            row => row.Id == userId && row.MergedIntoId == null,
            cancellationToken) is not { } user)
            return new UserNotFoundError(userId);

        change(user);
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (LastTenantAdminException)
        {
            db.ChangeTracker.Clear();
            return new LastTenantAdminError();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new ConcurrencyConflictError();
        }

        return new Success();
    }
}
