using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Identity.Application;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.Modules.Identity.Infrastructure.Database;

namespace Moderato.Modules.Identity.Infrastructure;

// On the DbContext, not UserManager: a user and its first login are one transaction, which UserManager has no call for.
internal sealed class IdentityAppUserStore(
    IdentityModuleDbContext db,
    TimeProvider time,
    IServiceProvider services
) : IAppUserStore
{
    private const int MaxAttempts = 20;

    // An own role source can be asked at every request; the time is no reason to write every time.
    private static readonly TimeSpan SyncInterval = TimeSpan.FromMinutes(1);

    public bool HasUsersPerTenant => db is PerTenantIdentityModuleDbContext;

    public async ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id.Value, ct);
        return user is null ? null : await ToAppUserAsync(user, ct);
    }

    public async ValueTask<AppUser?> FindByLoginAsync(
        string loginProvider,
        string providerKey,
        CancellationToken ct)
    {
        var user = await db.UserLogins.AsNoTracking()
            .Where(login => login.LoginProvider == loginProvider && login.ProviderKey == providerKey)
            .Join(db.Users.AsNoTracking(), login => login.UserId, user => user.Id, (_, user) => user)
            .SingleOrDefaultAsync(ct);
        return user is null ? null : await ToAppUserAsync(user, ct);
    }

    public async ValueTask<IReadOnlyList<AppUserEmail>> FindByEmailAsync(string email, CancellationToken ct)
    {
        var normalized = email.ToUpperInvariant();
        var rows = await db.Users.AsNoTracking()
            .Where(user => user.NormalizedEmail == normalized && user.MergedIntoId == null)
            .ToListAsync(ct);
        var users = new List<AppUserEmail>();
        foreach (var row in rows)
        {
            // A new login would go around the second step: only its owner adds one, from the account page.
            var canLink = row.EmailConfirmed && !row.TwoFactorEnabled;
            users.Add(new AppUserEmail(await ToAppUserAsync(row, ct), canLink));
        }

        return users;
    }

    public async ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct)
    {
        Add(db, user, login);
        return await TrySaveAsync(ct);
    }

    // The caller saves.
    public static void Add(IdentityModuleDbContext db, AppUser user, UserLoginInfo login)
    {
        // Identity wants a unique user name; without a password nobody can sign in with it.
        var name = user.Id.ToString();
        var row = new IdentityModuleUser(name)
        {
            Id = user.Id.Value,
            NormalizedUserName = name.ToUpperInvariant(),
            DisplayName = Shortened(user.DisplayName),
            IsEnabled = user.IsEnabled,
            LockoutEnabled = true,
        };
        db.Users.Add(row);
        db.UserLogins.Add(ToRow(user.Id, login));
        db.AppUserRoles.AddRange(user.Roles.Select(role => ToRow(user.Id, role)));
    }

    public async ValueTask UpdateAsync(AppUser user, CancellationToken ct)
    {
        await ChangeAsync(user.Id, user.Roles, row =>
        {
            row.DisplayName = Shortened(user.DisplayName);
            row.IsEnabled = user.IsEnabled;
        }, ct);
        if (!user.IsEnabled)
            await services.EndAccessAsync(user.Id, ct);
    }

    public ValueTask SetRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct) =>
        ChangeAsync(user, roles, _ => { }, ct);

    public async ValueTask RefreshRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct)
    {
        db.IsRoleRefresh = true;
        try
        {
            await SetRolesAsync(user, roles, ct);
        }
        finally
        {
            db.IsRoleRefresh = false;
        }
    }

    public ValueTask KeepProviderProfileAsync(AppUserId user, ProviderProfile profile, CancellationToken ct) =>
        ChangeAsync(user, roles: null, row =>
        {
            if (profile.Name is { } name)
            {
                row.DisplayName = Shortened(name);
                row.IsNameFromProvider = true;
            }

            if (profile.Email is { Length: <= StringLengths.Default } email)
            {
                row.Email = email;
                row.NormalizedEmail = email.ToUpperInvariant();
                row.EmailConfirmed = profile.IsEmailVerified;
                row.IsEmailFromProvider = true;
            }
        }, ct);

    // Not a change of the user: no audit record, no new concurrency stamp.
    public async ValueTask MarkRolesSyncedAsync(AppUserId user, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var due = now - SyncInterval;
        await db.Users
            .Where(row => row.Id == user.Value && (row.RolesSyncedAt == null || row.RolesSyncedAt <= due))
            .ExecuteUpdateAsync(row => row.SetProperty(u => u.RolesSyncedAt, now), ct);
    }

    public async ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct)
    {
        if (await OwnerAsync(login, ct) is { } owner)
            return owner == user.Value;

        if (await db.Users.AsNoTracking().SingleOrDefaultAsync(
            row => row.Id == user.Value && row.MergedIntoId == null,
            ct) is not { } row)
            return false;

        db.UserLogins.Add(ToRow(user, login));
        await services.StageLoginNoticeAsync(row, login);
        return await TrySaveAsync(ct) || await OwnerAsync(login, ct) == user.Value;
    }

    public async ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct) =>
        await db.UserLogins.AsNoTracking()
            .Where(login => login.UserId == user.Value)
            .Select(login => new UserLoginInfo(login.LoginProvider, login.ProviderKey, login.ProviderDisplayName))
            .ToListAsync(ct);

    // Identity's concurrency stamp decides who is first: parallel requests of one session refresh the same roles, and
    // the others then find nothing left to change.
    private async ValueTask ChangeAsync(
        AppUserId user,
        IReadOnlyList<string>? roles,
        Action<IdentityModuleUser> change,
        CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await ChangeOnceAsync(user, roles, change, ct);
                return;
            }
            catch (DbUpdateException exception)
                when (attempt < MaxAttempts && (exception is DbUpdateConcurrencyException || IsDuplicate(exception)))
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task ChangeOnceAsync(
        AppUserId user,
        IReadOnlyList<string>? roles,
        Action<IdentityModuleUser> change,
        CancellationToken ct)
    {
        var row = await db.Users.SingleOrDefaultAsync(u => u.Id == user.Value, ct)
            ?? throw new InvalidOperationException($"App user {user} does not exist.");
        change(row);
        if (roles is not null)
            await ChangeRolesAsync(user, roles, ct);

        if (!db.ChangeTracker.HasChanges())
            return;

        row.ConcurrencyStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(ct);
    }

    private async Task ChangeRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct)
    {
        var stored = await db.AppUserRoles.Where(role => role.UserId == user.Value && role.UnitId == null).ToListAsync(
            ct);
        db.AppUserRoles.RemoveRange(stored.Where(role => !roles.Contains(role.Role, StringComparer.Ordinal)));
        db.AppUserRoles.AddRange(
            roles.Except(stored.Select(role => role.Role), StringComparer.Ordinal).Select(role => ToRow(user, role)));
    }

    private Task<Guid?> OwnerAsync(UserLoginInfo login, CancellationToken ct) =>
        db.UserLogins.AsNoTracking()
            .Where(row => row.LoginProvider == login.LoginProvider && row.ProviderKey == login.ProviderKey)
            .Select(row => (Guid?)row.UserId)
            .SingleOrDefaultAsync(ct);

    // False: a concurrent sign-in took the login first; nothing was saved.
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public static bool IsDuplicate(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    private async Task<AppUser> ToAppUserAsync(IdentityModuleUser user, CancellationToken ct)
    {
        var roles = await db.AppUserRoles.AsNoTracking()
            .Where(role => role.UserId == user.Id)
            .Select(role => new { role.Role, IsOnUnit = role.UnitId != null })
            .Distinct()
            .ToListAsync(ct);
        return new AppUser(AppUserId.From(user.Id), user.DisplayName)
        {
            IsEnabled = user.IsEnabled,
            Roles = [.. roles.Where(role => !role.IsOnUnit).Select(role => role.Role).Order(StringComparer.Ordinal)],
            UnitRoles = [.. roles.Where(role => role.IsOnUnit).Select(role => role.Role).Order(StringComparer.Ordinal)],
        };
    }

    public static IdentityUserLogin<Guid> ToRow(AppUserId user, UserLoginInfo login) => new()
    {
        UserId = user.Value,
        LoginProvider = login.LoginProvider,
        ProviderKey = login.ProviderKey,
        ProviderDisplayName = login.ProviderDisplayName,
    };

    private static AppUserRoleRow ToRow(AppUserId user, string role) => new() { UserId = user.Value, Role = role };

    private static string Shortened(string name) =>
        name.Length <= StringLengths.Default ? name : name[..StringLengths.Default];
}
