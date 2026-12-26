using System.Net;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingLogins(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_added_login_signs_in_as_the_same_user_whatever_its_address()
    {
        await using var app = await StartAsync();
        var email = LoginsApp.NewEmail();
        var (browser, id) = await app.SignedInAsync(LoginsApp.Person(email));
        var other = LoginsApp.Person(LoginsApp.NewEmail(), isVerified: false);

        Assert.Equal("/my-account?login=added", await app.AddLoginAsync(browser, other));

        Assert.True(await LoginsApp.IsSignedInAsync(browser));
        Assert.Equal(id, await InvitationApp.IdOfAsync((await app.SignInAsync(other)).Browser));
        Assert.Single(app.AddedLoginMails(email));
        Assert.Equal(1, await AuditedAsync(app, "audit.identity.login-added", id));
    }

    [Fact]
    public async Task A_login_that_is_yours_already_changes_nothing()
    {
        await using var app = await StartAsync();
        var person = LoginsApp.Person(LoginsApp.NewEmail());
        var (browser, id) = await app.SignedInAsync(person);

        Assert.Equal("/my-account?login=own", await app.AddLoginAsync(browser, person));
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Fact]
    public async Task A_login_for_another_tenant_is_refused()
    {
        await using var app = await StartAsync();
        var (browser, id) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()));

        var page = await app.AddLoginAsync(browser, LoginsApp.Person(email: null, tenant: TestTenants.Globex));

        Assert.Equal("/my-account?login=refused", page);
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Fact]
    public async Task Without_a_session_there_is_nothing_to_add_a_login_to()
    {
        await using var app = await StartAsync();
        using var browser = app.App.App.CreateBrowser();

        using var answer = await browser.NavigateAsync("/bff/login/add?returnUrl=/my-account");

        Assert.StartsWith("/bff/login?", answer.Headers.Location?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_removed_login_no_longer_signs_in_as_the_user_and_the_other_sessions_end()
    {
        await using var app = await StartAsync();
        var kept = LoginsApp.Person(LoginsApp.NewEmail());
        var (browser, id) = await app.SignedInAsync(kept);
        var first = Assert.Single(await LoginsApp.LoginsAsync(browser));
        var removed = LoginsApp.Person(email: null);
        await app.AddLoginAsync(browser, removed);
        var (elsewhere, _) = await app.SignInAsync(removed);
        var login = Assert.Single(await LoginsApp.LoginsAsync(browser), item => item != first);

        using var answer = await LoginsApp.RemoveOwnAsync(browser, login);

        await answer.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.True(await LoginsApp.IsSignedInAsync(browser));
        Assert.False(await LoginsApp.IsSignedInAsync(elsewhere));
        Assert.NotEqual(id, await InvitationApp.IdOfAsync((await app.SignInAsync(removed)).Browser));
        Assert.True(await AuditedAsync(app, "audit.identity.login-removed", id) >= 1);
        using var again = await LoginsApp.RemoveOwnAsync(browser, login);
        await again.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_last_login_stays()
    {
        await using var app = await StartAsync();
        var (browser, id) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()));
        var (admin, _) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "admin");
        var login = Assert.Single(await LoginsApp.LoginsAsync(browser));

        using var own = await LoginsApp.RemoveOwnAsync(browser, login);
        using var byAdmin = await LoginsApp.RemoveAsync(admin, id, login);

        await own.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-login");
        await byAdmin.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.last-login");
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Fact]
    public async Task Of_two_logins_removed_at_the_same_moment_one_stays()
    {
        await using var app = await StartAsync();
        var person = LoginsApp.Person(LoginsApp.NewEmail());
        var (browser, id) = await app.SignedInAsync(person);
        for (var round = 0; round < 3; round++)
        {
            await app.AddLoginAsync(browser, LoginsApp.Person(email: null));
            var logins = await LoginsApp.LoginsAsync(browser);
            Assert.Equal(2, logins.Length);

            var answers = await Task.WhenAll(logins.Select(
                login => Task.Run(() => LoginsApp.RemoveOwnAsync(browser, login), Cancel)));

            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.NoContent);
            Assert.Equal(1, await app.LoginCountAsync(id));
        }
    }

    [Fact]
    public async Task An_administrator_who_removes_a_login_ends_every_session_of_the_user()
    {
        await using var app = await StartAsync();
        var (browser, id) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()));
        await app.AddLoginAsync(browser, LoginsApp.Person(email: null));
        var (admin, _) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "admin");
        var login = (await LoginsApp.LoginsAsync(browser))[0];
        using var refused = await LoginsApp.RemoveAsync(browser, id, login);
        await refused.AssertStatusAsync(HttpStatusCode.Forbidden);

        using var answer = await LoginsApp.RemoveAsync(admin, id, login);

        await answer.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.False(await LoginsApp.IsSignedInAsync(browser));
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Fact]
    public async Task An_administrator_of_one_unit_cannot_remove_a_login_of_somebody_with_a_role_elsewhere()
    {
        await using var app = await StartAsync();
        var (browser, id) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "auditor");
        await app.AddLoginAsync(browser, LoginsApp.Person(email: null));
        var (unitAdmin, _) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "unit-admin@unit");

        using var answer = await LoginsApp.RemoveAsync(unitAdmin, id, (await LoginsApp.LoginsAsync(browser))[0]);

        Assert.True(answer.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound
            or HttpStatusCode.UnprocessableEntity);
        Assert.Equal(2, await app.LoginCountAsync(id));
    }

    private static async Task<int> AuditedAsync(LoginsApp app, string key, Guid user)
    {
        var records = await app.App.OutboxAsync();
        return records.Count(body => body.Contains($"\"{key}\"", StringComparison.Ordinal)
            && body.Contains($"{user}", StringComparison.OrdinalIgnoreCase));
    }

    private Task<LoginsApp> StartAsync() => LoginsApp.StartAsync(database.Database.ConnectionString);
}
