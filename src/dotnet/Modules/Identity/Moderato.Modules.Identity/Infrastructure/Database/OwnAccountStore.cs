using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure.Database;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class OwnAccountStore(
    IdentityModuleDbContext db
) : IOwnAccountStore,
    IUserProfiles,
    IBffUserProfiles
{
    // Two devices that make the first change at once.
    private static readonly SaveErrors<UserProfile, ConcurrencyConflictError> Errors =
        new SaveErrors<UserProfile, ConcurrencyConflictError>(conflict => conflict)
            .OnUniqueIndex(IdentityModuleTables.UserProfileKey, _ => new ConcurrencyConflictError());

    // The user first: only that row has the tenant filter.
    public async Task<OwnAccount?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await db.Users.SingleOrDefaultAsync(row => row.Id == userId, cancellationToken) is not { } user)
            return null;

        var profile = await db.UserProfiles.SingleOrDefaultAsync(row => row.UserId == userId, cancellationToken)
            ?? UserProfile.Of(userId);
        return new OwnAccount(profile, user.DisplayName)
        {
            IsNameFromProvider = user.IsNameFromProvider,
            Email = user.Email,
            IsEmailVerified = user.Email is not null && user.EmailConfirmed,
            IsEmailFromProvider = user.IsEmailFromProvider,
            HasPassword = user.PasswordHash is not null,
        };
    }

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(
        OwnAccount account,
        string name,
        CancellationToken cancellationToken)
    {
        var user = db.Users.Local.Single(row => row.Id == account.Profile.UserId);
        if (user.DisplayName != name)
        {
            user.DisplayName = name;
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
        }

        return await db.SaveAggregateAsync(account.Profile, Errors, cancellationToken);
    }

    async Task<UserProfileDetails?> IUserProfiles.FindAsync(Guid appUserId, CancellationToken cancellationToken) =>
        await FindAsync(appUserId, cancellationToken) is { } account ? account.ToDetails() : null;

    // /bff/user is read before the request has its tenant; an app user id is unique over all tenants.
    async ValueTask<BffUserProfile?> IBffUserProfiles.FindAsync(string userId, CancellationToken ct) =>
        AppUserId.TryParse(userId, CultureInfo.InvariantCulture, out var id)
            ? await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(user => user.Id == id.Value)
                .Select(user => new BffUserProfile(
                    user.DisplayName,
                    user.Email,
                    db.UserProfiles.Where(profile => profile.UserId == user.Id)
                        .Select(profile => profile.Language)
                        .SingleOrDefault()))
                .SingleOrDefaultAsync(ct)
            : null;
}
