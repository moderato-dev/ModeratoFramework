using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class EndingTheSessionsOfAUser(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Blocking_ends_every_session_and_unblocking_brings_none_back()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("block-admin", TestTenants.Acme, "admin");
        using var laptop = await app.SignInAsync("block-user");
        using var phone = await app.SignInAsync("block-user");

        using var disabled = await admin.SwitchUserAsync(laptop.Id, "disable");
        using var enabled = await admin.SwitchUserAsync(laptop.Id, "enable");

        await disabled.AssertStatusAsync(HttpStatusCode.NoContent);
        await enabled.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(
            (HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized),
            (await laptop.MeAsync(), await phone.MeAsync()));
        using var again = await app.SignInAsync("block-user");
        Assert.Equal(HttpStatusCode.OK, await again.MeAsync());
    }

    [Fact]
    public async Task Blocking_ends_the_other_access_too_and_again_when_that_failed()
    {
        var access = new OtherAccess { IsFailing = true };
        await using var app = await StartAsync(access);
        using var admin = await app.SignInAsync("access-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("access-user");

        using var failed = await admin.SwitchUserAsync(user.Id, "disable");
        access.IsFailing = false;
        using var retried = await admin.SwitchUserAsync(user.Id, "disable");

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        await retried.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal([AppUserId.From(user.Id)], access.Ended);
        Assert.Equal(HttpStatusCode.Unauthorized, await user.MeAsync());
    }

    [Fact]
    public async Task A_block_in_the_app_user_store_ends_the_other_access_too()
    {
        var access = new OtherAccess();
        await using var app = await StartAsync(access);
        using var user = await app.SignInAsync("store-user");
        await using (var scope = app.InTenant(TestTenants.Acme))
        {
            var store = scope.ServiceProvider.GetRequiredService<IAppUserStore>();
            var stored = (await store.FindByIdAsync(AppUserId.From(user.Id), Cancel))!;
            await store.UpdateAsync(stored with { IsEnabled = false }, Cancel);
        }

        Assert.Equal([AppUserId.From(user.Id)], access.Ended);
        Assert.Equal(HttpStatusCode.Unauthorized, await user.MeAsync());
    }

    [Fact]
    public async Task Another_password_by_the_user_or_an_administrator_ends_the_other_access_and_a_lockout_does_not()
    {
        var access = new OtherAccess();
        await using var app = await StartAsync(access);
        using var user = await app.SignInAsync("password-access-user");
        await using var scope = app.InTenant(TestTenants.Acme);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var row = (await users.FindByIdAsync(user.Id.ToString()))!;

        Assert.True((await users.AddPasswordAsync(row, "First-password-1")).Succeeded);
        Assert.Equal(1, access.PasswordsChanged);
        Assert.False((await users.ChangePasswordAsync(row, "Wrong-password-1", "Second-password-1")).Succeeded);
        Assert.True((await users.SetLockoutEndDateAsync(row, app.Time.GetUtcNow().AddHours(1))).Succeeded);
        Assert.Equal(1, access.PasswordsChanged);
        Assert.True((await users.ChangePasswordAsync(row, "First-password-1", "Second-password-1")).Succeeded);
        Assert.Equal(2, access.PasswordsChanged);
        var token = await users.GeneratePasswordResetTokenAsync(row);
        Assert.True((await users.ResetPasswordAsync(row, token, "Third-password-1")).Succeeded);

        Assert.Equal(3, access.PasswordsChanged);
        Assert.Empty(access.Ended);
    }

    [Fact]
    public async Task A_block_with_the_user_manager_ends_the_other_access_too()
    {
        var access = new OtherAccess();
        await using var app = await StartAsync(access);
        using var user = await app.SignInAsync("manager-user");
        await using (var scope = app.InTenant(TestTenants.Acme))
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
            var row = (await users.FindByIdAsync(user.Id.ToString()))!;
            row.DisplayName = "Still welcome";
            Assert.True((await users.UpdateAsync(row)).Succeeded);
            Assert.Empty(access.Ended);
            row.IsEnabled = false;
            Assert.True((await users.UpdateAsync(row)).Succeeded);
        }

        Assert.Equal([AppUserId.From(user.Id)], access.Ended);
        Assert.Equal(HttpStatusCode.Unauthorized, await user.MeAsync());
    }

    [Fact]
    public async Task Another_password_ends_every_session()
    {
        await using var app = await StartAsync();
        using var user = await app.SignInAsync("password-user");
        await using (var scope = app.InTenant(TestTenants.Acme))
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
            var row = (await users.FindByIdAsync(user.Id.ToString()))!;
            Assert.True((await users.AddPasswordAsync(row, "Correct-horse-9")).Succeeded);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await user.MeAsync());
    }

    [Fact]
    public async Task Another_role_ends_the_sessions_of_that_user_only()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("role-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("role-user");

        using var assigned = await admin.AssignAsync(user.Id, "teller");
        using var signedInAgain = await app.SignInAsync("role-user");

        await assigned.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(
            (HttpStatusCode.Unauthorized, HttpStatusCode.OK, HttpStatusCode.OK),
            (await user.MeAsync(), await signedInAgain.MeAsync(), await admin.MeAsync()));
    }

    [Fact]
    public async Task A_role_taken_away_ends_the_sessions()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("less-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("less-user", TestTenants.Acme, "teller");

        using var removed = await admin.RemoveAsync(user.Id, "teller");

        await removed.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.Unauthorized, await user.MeAsync());
    }

    [Fact]
    public async Task A_change_of_the_role_itself_ends_no_session()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("own-admin", TestTenants.Acme, "admin");
        var role = await admin.CreateAsync("Temporary");
        using var user = await app.SignInAsync("own-user", TestTenants.Acme, role.Role);

        using var deleted = await admin.DeleteAsync(role.Role);

        await deleted.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.OK, await user.MeAsync());
    }

    [Fact]
    public async Task An_admin_ends_one_session_or_all_of_them()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("end-admin", TestTenants.Acme, "admin");
        using var first = await app.SignInAsync("end-user");
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var second = await app.SignInAsync("end-user");
        using var third = await app.SignInAsync("end-user");
        var oldest = (await admin.SessionsAsync(first.Id)).Items[^1].UserSessionId;

        using var one = await admin.EndSessionsAsync(first.Id, oldest);
        var afterOne = (await first.MeAsync(), await second.MeAsync(), await third.MeAsync());
        using var all = await admin.EndSessionsAsync(first.Id);

        await one.AssertStatusAsync(HttpStatusCode.NoContent);
        await all.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.OK, HttpStatusCode.OK), afterOne);
        Assert.Equal(
            (HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.OK),
            (await second.MeAsync(), await third.MeAsync(), await admin.MeAsync()));
        Assert.All((await admin.SessionsAsync(first.Id)).Items, session => Assert.False(session.IsOpen));
    }

    [Fact]
    public async Task Ending_sessions_is_in_the_audit_log_with_who_did_it_and_for_whom()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("log-admin", TestTenants.Acme, "admin");
        using var user = await app.SignInAsync("log-user");
        using var phone = await app.SignInAsync("log-user");

        using var ended = await admin.EndSessionsAsync(user.Id);
        using var again = await admin.EndSessionsAsync(user.Id);

        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        await using var scope = app.InTenant(TestTenants.Acme);
        var bodies = await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<byte[]>(
                $"SELECT Body AS [Value] FROM [identity].OutboxMessages WHERE Type = 'identity.audit-recorded.v1'")
            .ToListAsync(Cancel);
        var record = Assert.Single(
            bodies.Select(
                body => JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(body, JsonSerializerOptions.Web)!),
            record => record.ScopeKey == "audit.identity.user-sessions-ended"
                && record.EntityId == user.Id.ToString());
        Assert.Equal((admin.Id.ToString(), "security"), (record.UserId, record.Category));
        Assert.Equal("2", record.ScopeParameters["count"].Value);
    }

    [Fact]
    public async Task The_sessions_of_a_user_of_another_tenant_are_not_found()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("far-admin", TestTenants.Acme, "admin");
        using var stranger = await app.SignInAsync("far-user", TestTenants.Globex);

        using var read = await admin.TrySessionsAsync(stranger.Id);
        using var ended = await admin.EndSessionsAsync(stranger.Id);

        await read.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        await ended.AssertProblemAsync(HttpStatusCode.NotFound, "identity.user-not-found");
        Assert.Equal(HttpStatusCode.OK, await stranger.MeAsync());
    }

    [Fact]
    public async Task Only_who_may_reads_or_ends_the_sessions_of_others()
    {
        await using var app = await StartAsync();
        using var teller = await app.SignInAsync("may-teller", TestTenants.Acme, "teller");

        using var read = await teller.TrySessionsAsync(teller.Id);
        using var ended = await teller.EndSessionsAsync(teller.Id);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (read.StatusCode, ended.StatusCode));
    }

    [Fact]
    public async Task A_user_sees_the_own_sessions_and_ends_the_others()
    {
        await using var app = await StartAsync();
        using var here = await app.SignInAsync("own-sessions");
        using var there = await app.SignInAsync("own-sessions");

        using var listed = await here.SendAsync(HttpMethod.Get, "/bff/sessions");
        using var ended = await here.SendAsync(HttpMethod.Delete, "/bff/sessions?keepCurrent=true");

        await listed.AssertStatusAsync(HttpStatusCode.OK);
        var own = await listed.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal(2, own.GetProperty("sessions").GetArrayLength());
        await ended.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(
            (HttpStatusCode.OK, HttpStatusCode.Unauthorized),
            (await here.MeAsync(), await there.MeAsync()));
    }

    private Task<RolesApp> StartAsync(OtherAccess? access = null) => RolesApp.StartAsync(
        database.Database.ConnectionString,
        services: services =>
        {
            if (access is not null)
                services.AddSingleton<IUserAccessEnder>(access);
        });

    private sealed class OtherAccess : IUserAccessEnder
    {
        public bool IsFailing { get; set; }

        public List<AppUserId> Ended { get; } = [];

        public int PasswordsChanged { get; private set; }

        public Task EndAfterPasswordChangeAsync(AppUserId user, CancellationToken ct)
        {
            PasswordsChanged++;
            return Task.CompletedTask;
        }

        public Task EndAsync(AppUserId user, CancellationToken ct)
        {
            if (IsFailing)
                throw new InvalidOperationException("The tokens cannot be reached.");

            Ended.Add(user);
            return Task.CompletedTask;
        }
    }
}
