using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// The app user store contract on <see cref="InMemoryAppUserStore"/>: a login belongs to one app user, created with it
/// in one step.
/// </summary>
public sealed class KeepingAppUsersInMemory
{
    private static readonly UserLoginInfo Login = new("oidc|https://idp.test/", "k-1", null);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
    private readonly InMemoryAppUserStore _store = new();

    [Fact]
    public async Task Creating_an_app_user_with_its_login_stores_both()
    {
        var user = new AppUser(AppUserId.New(_time), "First");

        Assert.True(await _store.CreateAsync(user, Login, TestContext.Current.CancellationToken));

        Assert.Equal(
            user,
            await _store.FindByLoginAsync(
                Login.LoginProvider,
                Login.ProviderKey,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Creating_an_app_user_with_a_login_that_is_taken_creates_nothing()
    {
        var first = new AppUser(AppUserId.New(_time), "First");
        var second = new AppUser(AppUserId.New(_time), "Second");
        await _store.CreateAsync(first, Login, TestContext.Current.CancellationToken);

        Assert.False(
            await _store.CreateAsync(
                second,
                new UserLoginInfo(Login.LoginProvider, Login.ProviderKey, null),
                TestContext.Current.CancellationToken));

        Assert.Null(await _store.FindByIdAsync(second.Id, TestContext.Current.CancellationToken));
        Assert.Equal(
            first,
            await _store.FindByLoginAsync(
                Login.LoginProvider,
                Login.ProviderKey,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Adding_a_login_that_belongs_to_another_app_user_is_refused()
    {
        var first = new AppUser(AppUserId.New(_time), "First");
        var second = new AppUser(AppUserId.New(_time), "Second");
        await _store.CreateAsync(first, Login, TestContext.Current.CancellationToken);
        await _store.CreateAsync(
            second,
            new UserLoginInfo("persona", "p-1", null),
            TestContext.Current.CancellationToken);

        Assert.False(await _store.AddLoginAsync(second.Id, Login, TestContext.Current.CancellationToken));
        Assert.True(await _store.AddLoginAsync(first.Id, Login, TestContext.Current.CancellationToken));
    }
}
