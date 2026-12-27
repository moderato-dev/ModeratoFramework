using Moderato.Modules.Identity.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.TwoFactor;

// The second step of one account: what it has, checking it, turning it on and off.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class SecondSteps(
    UserManager<IdentityModuleUser> users,
    IdentityModuleDbContext db,
    AuthenticatorKeys keys,
    TwoFactorSettings settings,
    ISecurityEventRecorder events,
    TimeProvider time,
    IPasskeyAccounts? passkeys = null
) : ISecondStep
{
    public IPasskeyAccounts? Passkeys => passkeys is { IsSecondStep: true } ? passkeys : null;

    public Task<IdentityModuleUser?> FindUserAsync(string userId) => users.FindByIdAsync(userId);

    public async Task<SecondStepRow> RowOfAsync(IdentityModuleUser user, CancellationToken ct) =>
        await db.SecondSteps.FindAsync([user.Id], ct)
        ?? db.SecondSteps.Add(new SecondStepRow { UserId = user.Id }).Entity;

    public async Task<bool> HasPasskeyAsync(IdentityModuleUser user, CancellationToken ct) =>
        Passkeys is not null && await db.UserPasskeys.AnyAsync(passkey => passkey.UserId == user.Id, ct);

    public Task<bool> CheckAuthenticatorAsync(IdentityModuleUser user, string code, CancellationToken ct) =>
        AttemptAsync(user, async () =>
        {
            var row = await RowOfAsync(user, ct);
            if (keys.Read(row.AuthenticatorKey) is not { } key
                || Totp.FindStep(key, WithoutSpaces(code), time.GetUtcNow(), row.LastTimeStep) is not { } step)
                return false;

            row.LastTimeStep = step;
            return true;
        });

    public async Task<bool> UseRecoveryCodeAsync(IdentityModuleUser user, string code, CancellationToken ct)
    {
        if (!settings.WaysBack.HasRecoveryCodes)
            return false;

        var row = await RowOfAsync(user, ct);
        var isUsed = await AttemptAsync(user, () =>
        {
            if (RecoveryCodes.Without(row.RecoveryCodeHashes, user.Id, code) is not { } left)
                return Task.FromResult(false);

            row.RecoveryCodeHashes = left;
            return Task.FromResult(true);
        });
        if (isUsed)
        {
            await RecordAsync(SecurityEventKeys.RecoveryCodeUsed, user, new Dictionary<string, AuditValue>
            {
                ["left"] = RecoveryCodes.CountOf(row.RecoveryCodeHashes),
            });
        }

        return isUsed;
    }

    // Counts the attempt before the check: requests at the same moment cannot guess more often than the lockout
    // allows. A change by another request at that moment refuses this one.
    public async Task<bool> AttemptAsync(IdentityModuleUser user, Func<Task<bool>> check)
    {
        user.LockoutEnabled = true;
        if (await users.IsLockedOutAsync(user) || !(await users.AccessFailedAsync(user)).Succeeded || !await check())
            return false;

        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        return await SaveAsync(user);
    }

    // Null: the code is wrong, or the set-up took too long.
    public async Task<SetUpResult?> SetAuthenticatorAsync(
        IdentityModuleUser user,
        string state,
        string code,
        CancellationToken ct)
    {
        if (keys.ReadNew(user, state) is not { } key
            || Totp.FindStep(key, WithoutSpaces(code), time.GetUtcNow()) is not { } step)
            return null;

        var row = await RowOfAsync(user, ct);
        row.AuthenticatorKey = keys.Protect(key);
        row.LastTimeStep = step;
        var codes = await TurnOnAsync(user, ct);
        if (!await SaveAsync(user))
            return null;

        await RecordAsync(SecurityEventKeys.TwoFactorTurnedOn, user);
        return new SetUpResult(codes);
    }

    public async Task<IReadOnlyList<string>?> TurnOnAsync(IdentityModuleUser user, CancellationToken ct)
    {
        var row = await RowOfAsync(user, ct);
        user.TwoFactorEnabled = true;
        row.IsSetUpRequired = false;
        return settings.WaysBack.HasRecoveryCodes && row.RecoveryCodeHashes.Length == 0
            ? NewRecoveryCodes(user, row)
            : null;
    }

    public async Task TurnOffWithoutAuthenticatorAsync(IdentityModuleUser user, CancellationToken ct)
    {
        if ((await RowOfAsync(user, ct)).AuthenticatorKey is null)
            await ClearAsync(user, ct);
    }

    public async Task<bool> TurnOffAsync(IdentityModuleUser user, CancellationToken ct)
    {
        await ClearAsync(user, ct);
        if (Passkeys is not null)
            await RemovePasskeysAsync(user, ct);

        if (!await SaveAsync(user))
            return false;

        await RecordAsync(SecurityEventKeys.TwoFactorTurnedOff, user);
        return true;
    }

    public async Task<IReadOnlyList<string>?> ReplaceRecoveryCodesAsync(IdentityModuleUser user, CancellationToken ct)
    {
        var codes = NewRecoveryCodes(user, await RowOfAsync(user, ct));
        if (!await SaveAsync(user))
            return null;

        await RecordAsync(SecurityEventKeys.RecoveryCodesCreated, user);
        return codes;
    }

    // Not saved yet.
    public async Task ClearAsync(IdentityModuleUser user, CancellationToken ct)
    {
        var row = await RowOfAsync(user, ct);
        user.TwoFactorEnabled = false;
        row.AuthenticatorKey = null;
        row.RecoveryCodeHashes = "";
        row.IsSetUpRequired = false;
    }

    // Not saved yet.
    public async Task RemovePasskeysAsync(IdentityModuleUser user, CancellationToken ct) =>
        db.UserPasskeys.RemoveRange(
            await db.UserPasskeys.Where(passkey => passkey.UserId == user.Id).ToListAsync(ct));

    public async Task<bool> SaveAsync(IdentityModuleUser user)
    {
        try
        {
            return (await users.UpdateAsync(user)).Succeeded;
        }
        catch (DbUpdateException)
        {
            return false;   // two requests at the same moment made the first row
        }
    }

    public Task RecordAsync(
        string key,
        IdentityModuleUser user,
        IReadOnlyDictionary<string, AuditValue>? parameters = null)
    {
        var id = user.Id.ToString(null, CultureInfo.InvariantCulture);
        return events.RecordAsync(
            new SecurityEvent(key)
            {
                AccountUserId = id,
                UserId = id,
                Parameters = parameters ?? new Dictionary<string, AuditValue>(),
            },
            CancellationToken.None);
    }

    private static IReadOnlyList<string> NewRecoveryCodes(IdentityModuleUser user, SecondStepRow row)
    {
        var codes = RecoveryCodes.Create();
        row.RecoveryCodeHashes = RecoveryCodes.Join(user.Id, codes);
        return codes;
    }

    private static string WithoutSpaces(string code) => code.Replace(" ", "", StringComparison.Ordinal);
}

// The codes are shown this once; null: the app has none, or the user has them already.
internal sealed record SetUpResult(IReadOnlyList<string>? RecoveryCodes);
