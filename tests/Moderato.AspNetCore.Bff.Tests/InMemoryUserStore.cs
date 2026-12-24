using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>An account of <see cref="InMemoryUserStore"/>.</summary>
internal sealed class TestAccount : IOneTimePasswordAccount
{
    public string Id { get; init; } = Guid.NewGuid().ToString();

    public string? UserName { get; set; }

    public string? NormalizedUserName { get; set; }

    public string? Email { get; set; }

    public string? PasswordHash { get; set; }

    public DateTimeOffset? LockoutEnd { get; set; }

    public bool IsLockoutEnabled { get; set; }

    public int AccessFailedCount { get; set; }

    public bool IsTwoFactorEnabled { get; set; }

    public string? SecurityStamp { get; set; }

    public bool HasOneTimePassword { get; set; }

    public List<Claim> Claims { get; } = [];
}

/// <summary>
/// ASP.NET Core Identity's store contracts in memory (passwords, lockout, claims): the local sign-in scheme runs on any
/// Identity store; the EF Core one is the identity module's.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class InMemoryUserStore
    : IUserPasswordStore<TestAccount>,
        IUserLockoutStore<TestAccount>,
        IUserClaimStore<TestAccount>,
        IUserEmailStore<TestAccount>,
        IUserTwoFactorStore<TestAccount>,
        IUserSecurityStampStore<TestAccount>
{
    private readonly ConcurrentDictionary<string, TestAccount> _accounts = new(StringComparer.Ordinal);

    public Task<IdentityResult> CreateAsync(TestAccount user, CancellationToken cancellationToken)
    {
        _accounts[user.Id] = user;
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<IdentityResult> UpdateAsync(TestAccount user, CancellationToken cancellationToken) =>
        CreateAsync(user, cancellationToken);

    public Task<IdentityResult> DeleteAsync(TestAccount user, CancellationToken cancellationToken)
    {
        _accounts.TryRemove(user.Id, out _);
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<TestAccount?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.GetValueOrDefault(userId));

    public Task<TestAccount?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.Values.FirstOrDefault(account => account.NormalizedUserName == normalizedUserName));

    public Task<string> GetUserIdAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id);

    public Task<string?> GetUserNameAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.UserName);

    public Task SetUserNameAsync(TestAccount user, string? userName, CancellationToken cancellationToken) =>
        Set(() => user.UserName = userName);

    public Task<string?> GetNormalizedUserNameAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.NormalizedUserName);

    public Task SetNormalizedUserNameAsync(
        TestAccount user,
        string? normalizedName,
        CancellationToken cancellationToken) => Set(() => user.NormalizedUserName = normalizedName);

    public Task SetPasswordHashAsync(TestAccount user, string? passwordHash, CancellationToken cancellationToken) =>
        Set(() => user.PasswordHash = passwordHash);

    public Task<string?> GetPasswordHashAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PasswordHash);

    public Task<bool> HasPasswordAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PasswordHash is not null);

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.LockoutEnd);

    public Task SetLockoutEndDateAsync(
        TestAccount user,
        DateTimeOffset? lockoutEnd,
        CancellationToken cancellationToken) => Set(() => user.LockoutEnd = lockoutEnd);

    public Task<int> IncrementAccessFailedCountAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(++user.AccessFailedCount);

    public Task ResetAccessFailedCountAsync(TestAccount user, CancellationToken cancellationToken) =>
        Set(() => user.AccessFailedCount = 0);

    public Task<int> GetAccessFailedCountAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.AccessFailedCount);

    public Task<bool> GetLockoutEnabledAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.IsLockoutEnabled);

    public Task SetLockoutEnabledAsync(TestAccount user, bool enabled, CancellationToken cancellationToken) =>
        Set(() => user.IsLockoutEnabled = enabled);

    public Task<IList<Claim>> GetClaimsAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult<IList<Claim>>([.. user.Claims]);

    public Task AddClaimsAsync(TestAccount user, IEnumerable<Claim> claims, CancellationToken cancellationToken) =>
        Set(() => user.Claims.AddRange(claims));

    public Task ReplaceClaimAsync(TestAccount user, Claim claim, Claim newClaim, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task RemoveClaimsAsync(TestAccount user, IEnumerable<Claim> claims, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IList<TestAccount>> GetUsersForClaimAsync(Claim claim, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task SetEmailAsync(TestAccount user, string? email, CancellationToken cancellationToken) =>
        Set(() => user.Email = email);

    public Task<string?> GetEmailAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Email);

    public Task<bool> GetEmailConfirmedAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    public Task SetEmailConfirmedAsync(TestAccount user, bool confirmed, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<TestAccount?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<string?> GetNormalizedEmailAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Email?.ToUpperInvariant());

    public Task SetNormalizedEmailAsync(
        TestAccount user,
        string? normalizedEmail,
        CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<bool> GetTwoFactorEnabledAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.IsTwoFactorEnabled);

    public Task SetTwoFactorEnabledAsync(TestAccount user, bool enabled, CancellationToken cancellationToken) =>
        Set(() => user.IsTwoFactorEnabled = enabled);

    public Task SetSecurityStampAsync(TestAccount user, string stamp, CancellationToken cancellationToken) =>
        Set(() => user.SecurityStamp = stamp);

    public Task<string?> GetSecurityStampAsync(TestAccount user, CancellationToken cancellationToken) =>
        Task.FromResult(user.SecurityStamp);

    public void Dispose()
    {
    }

    private static Task Set(Action set)
    {
        set();
        return Task.CompletedTask;
    }
}
