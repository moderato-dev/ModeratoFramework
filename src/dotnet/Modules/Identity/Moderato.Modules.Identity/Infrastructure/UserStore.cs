using Microsoft.EntityFrameworkCore;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UserStore(
    IdentityModuleDbContext db,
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
            .WhereIf(!string.IsNullOrEmpty(search), user => user.DisplayName.Contains(search!))
            .WhereIf(query.IsEnabled is not null, user => user.IsEnabled == query.IsEnabled);
        if (units is not null || query.Role is not null)
        {
            var given = db.AppUserRoles.AsNoTracking()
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
                    IsEnabled = user.IsEnabled,
                    LastSignInAt = user.LastSignInAt,
                },
                cancellationToken);
    }

    public Task<bool?> IsEnabledAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.Where(user => user.Id == userId)
            .Select(user => (bool?)user.IsEnabled)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<Result<SaveUserError>> SetEnabledAsync(
        Guid userId,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        if (await db.Users.SingleOrDefaultAsync(row => row.Id == userId, cancellationToken) is not { } user)
            return (SaveUserError)new UserNotFoundError(userId);

        user.IsEnabled = isEnabled;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (LastTenantAdminException)
        {
            db.ChangeTracker.Clear();
            return (SaveUserError)new LastTenantAdminError();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return (SaveUserError)new ConcurrencyConflictError();
        }

        if (!isEnabled)
            await services.EndAccessAsync(AppUserId.From(userId), cancellationToken);

        return new Success();
    }
}
