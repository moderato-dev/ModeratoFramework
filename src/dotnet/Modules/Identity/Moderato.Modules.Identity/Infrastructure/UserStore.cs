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
    IServiceProvider services
) : IUserStore
{
    public Task<PagedResult<UserListItem>> SearchAsync(UsersQuery query, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking()
            .WhereIf(!string.IsNullOrWhiteSpace(query.Search), user => user.DisplayName.Contains(query.Search!.Trim()))
            .WhereIf(query.IsEnabled is not null, user => user.IsEnabled == query.IsEnabled)
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .ToPagedResultAsync(
                query,
                user => new UserListItem
                {
                    AppUserId = user.Id,
                    DisplayName = user.DisplayName,
                    IsEnabled = user.IsEnabled,
                },
                cancellationToken);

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
