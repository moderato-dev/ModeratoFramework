using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MergingUsers(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Who_adds_the_login_of_another_own_user_makes_one_of_the_two()
    {
        await using var app = await StartAsync();
        var email = LoginsApp.NewEmail();
        var (browser, surviving) = await app.SignedInAsync(LoginsApp.Person(email), "auditor");
        var second = LoginsApp.Person(LoginsApp.NewEmail());
        var (other, merged) = await app.SignedInAsync(second, "teller", "auditor@unit", "auditor");

        var page = await app.AddLoginAsync(browser, second);
        Assert.StartsWith(BffDefaults.SignInPagePath, page, StringComparison.Ordinal);
        Assert.Equal(1, await app.LoginCountAsync(surviving));
        Assert.Equal("merge-users", (await browser.SignInStateAsync()).GetProperty("step").GetString());
        using var answer = await LoginsApp.AnswerAsync(browser, "merge-users", new { });

        await answer.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("/my-account?login=merged", (await answer.JsonAsync()).GetProperty("url").GetString());
        Assert.Equal(surviving, await InvitationApp.IdOfAsync(browser));
        Assert.False(await LoginsApp.IsSignedInAsync(other));
        Assert.Equal(surviving, await InvitationApp.IdOfAsync((await app.SignInAsync(second)).Browser));
        Assert.Equal(
            ["auditor", "auditor@unit", "teller"],
            (await app.App.RolesOfAsync(LoginsApp.Acme, surviving)).Order(StringComparer.Ordinal));
        Assert.Empty(await app.App.RolesOfAsync(LoginsApp.Acme, merged));
        Assert.Single(app.AddedLoginMails(email));
    }

    [Fact]
    public async Task Another_browser_cannot_answer_the_question()
    {
        await using var app = await StartAsync();
        var (browser, surviving) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()));
        var second = LoginsApp.Person(LoginsApp.NewEmail());
        var (other, _) = await app.SignedInAsync(second);
        await app.AddLoginAsync(browser, second);

        using var answer = await LoginsApp.AnswerAsync(other, "merge-users", new { });

        Assert.Equal(1, await app.LoginCountAsync(surviving));
        Assert.True(await LoginsApp.IsSignedInAsync(other));
    }

    [Fact]
    public async Task Other_modules_hear_it_once_and_the_audit_keeps_it()
    {
        await using var app = await StartAsync();
        var (surviving, merged) = await TwoUsersAsync(app);
        var (admin, _) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "admin");
        var addedBefore = await app.EventsAsync("identity.login-added.v1", surviving);

        using var answer = await LoginsApp.MergeAsync(admin, surviving, merged);

        await answer.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(1, await app.EventsAsync(AppUsersMergedIntegrationEvent.MessageType, merged));
        Assert.Equal(addedBefore, await app.EventsAsync("identity.login-added.v1", surviving));
        Assert.Contains(
            await app.App.OutboxAsync(),
            body => body.Contains("\"audit.identity.users-merged\"", StringComparison.Ordinal)
                && body.Contains($"{merged}", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task The_retired_user_is_gone_from_the_screens_but_keeps_its_name_for_the_records()
    {
        await using var app = await StartAsync();
        var (surviving, merged) = await TwoUsersAsync(app);
        var (admin, _) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "admin");
        using var answer = await LoginsApp.MergeAsync(admin, surviving, merged);
        await answer.AssertStatusAsync(HttpStatusCode.NoContent);

        using var opened = await admin.FetchAsync($"/api/moderato/identity/users/{merged}");
        await opened.AssertStatusAsync(HttpStatusCode.NotFound);
        using var again = await LoginsApp.MergeAsync(admin, surviving, merged);
        await again.AssertStatusAsync(HttpStatusCode.NotFound);
        var row = await app.InDatabaseAsync(db => db.Users.SingleAsync(user => user.Id == merged, Cancel));
        Assert.Equal(surviving, row.MergedIntoId);
        Assert.False(row.IsEnabled);
        Assert.Equal("Ada", row.DisplayName);
        Assert.Null(row.Email);
        Assert.False(await app.InDatabaseAsync(
            db => db.UserSessions.AnyAsync(session => session.UserId == merged, Cancel)));
    }

    [Fact]
    public async Task The_last_admin_of_the_tenant_can_go_when_the_other_one_gets_the_role()
    {
        await using var app = await StartAsync();
        var (surviving, merged) = await TwoUsersAsync(app);
        await app.InDatabaseAsync(db => db.AppUserRoles
            .Where(row => row.Role == "admin")
            .ExecuteDeleteAsync(Cancel));
        await app.GiveAsync(merged, "admin");
        await using var scope = app.App.InTenant(LoginsApp.Acme);

        var isMerged = await scope.ServiceProvider.GetRequiredService<IAppUserMerger>()
            .MergeAsync(AppUserId.From(surviving), AppUserId.From(merged), Cancel);

        Assert.True(isMerged);
        Assert.Equal(["admin"], await app.App.RolesOfAsync(LoginsApp.Acme, surviving));
    }

    [Fact]
    public async Task A_blocked_user_the_own_user_and_one_user_twice_are_refused()
    {
        await using var app = await StartAsync();
        var (surviving, merged) = await TwoUsersAsync(app);
        var (admin, own) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "admin");
        await app.InDatabaseAsync(db => db.Users
            .Where(user => user.Id == merged)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.IsEnabled, false), Cancel));

        using var blocked = await LoginsApp.MergeAsync(admin, surviving, merged);
        using var itself = await LoginsApp.MergeAsync(admin, surviving, surviving);
        using var self = await LoginsApp.MergeAsync(admin, own, surviving);

        await blocked.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.merge-blocked-user");
        await itself.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.merge-with-itself");
        await self.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.merge-own-account");
        Assert.Equal(1, await app.LoginCountAsync(surviving));
    }

    [Fact]
    public async Task A_user_of_another_tenant_is_not_there()
    {
        await using var app = await StartAsync();
        var (surviving, _) = await TwoUsersAsync(app);
        var (stranger, _) = await app.SignInAsync(
            LoginsApp.Person(LoginsApp.NewEmail(), tenant: TestTenants.Globex),
            TestTenants.Globex);
        var elsewhere = await InvitationApp.IdOfAsync(stranger);
        var (admin, _) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()), "admin");

        using var answer = await LoginsApp.MergeAsync(admin, surviving, elsewhere);

        await answer.AssertStatusAsync(HttpStatusCode.NotFound);
        Assert.True(await LoginsApp.IsSignedInAsync(stranger));
    }

    private static async Task<(Guid Surviving, Guid Merged)> TwoUsersAsync(LoginsApp app)
    {
        var (_, surviving) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()));
        var (_, merged) = await app.SignedInAsync(LoginsApp.Person(LoginsApp.NewEmail()));
        return (surviving, merged);
    }

    private Task<LoginsApp> StartAsync() => LoginsApp.StartAsync(database.Database.ConnectionString);
}
