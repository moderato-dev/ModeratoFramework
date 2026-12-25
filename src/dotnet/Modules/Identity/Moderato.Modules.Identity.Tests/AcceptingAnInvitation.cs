using System.Net;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.AccountMail;

namespace Moderato.Modules.Identity.Tests;

// The app is InviteOnly: without an invitation the sign-in ends at the refused page.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AcceptingAnInvitation(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private const string Acme = TestTenants.Acme;
    private const string Refused = "/account/accept-invitation?refused=true";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_person_is_in_the_tenant_with_the_roles_at_once_and_stays_a_user()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var email = NewEmail();
        var person = InvitationApp.Person(email);
        var token = await app.InviteAsync(admin, email, ["admin", "auditor"]);
        using var browser = app.App.CreateBrowser();

        Assert.Equal("/", await app.AcceptAsync(browser, token, person));

        Assert.Equal(["admin", "auditor"], await app.RolesOfAsync(Acme, await InvitationApp.IdOfAsync(browser)));
        Assert.DoesNotContain(await InvitationApp.ListAsync(browser), item => item.Email == email);
        using var again = app.App.CreateBrowser();
        using var callback = await app.App.SignInAsync(again, person, Acme);
        Assert.Equal("/", callback.Headers.Location?.ToString());
    }

    [Fact]
    public async Task An_invitation_for_a_unit_gives_the_role_there()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var email = NewEmail();
        var token = await app.InviteAsync(admin, email, ["auditor"], RolesApp.Unit);
        using var browser = app.App.CreateBrowser();

        Assert.Equal("/", await app.AcceptAsync(browser, token, InvitationApp.Person(email)));

        Assert.Equal(["auditor@unit"], await app.RolesOfAsync(Acme, await InvitationApp.IdOfAsync(browser)));
    }

    [Fact]
    public async Task A_user_who_is_there_already_gets_the_missing_roles()
    {
        await using var app = await StartAsync(InvitationAcceptance.AnyoneWithLink);
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var person = InvitationApp.Person(NewEmail());
        using var browser = app.App.CreateBrowser();
        var token = await app.InviteAsync(admin, NewEmail(), ["auditor"]);
        Assert.Equal("/", await app.AcceptAsync(browser, token, person));
        var id = await InvitationApp.IdOfAsync(browser);

        using var second = app.App.CreateBrowser();
        Assert.Equal(
            "/",
            await app.AcceptAsync(second, await app.InviteAsync(admin, NewEmail(), ["auditor", "inviter"]), person));

        Assert.Equal(id, await InvitationApp.IdOfAsync(second));
        Assert.Equal(["auditor", "inviter"], await app.RolesOfAsync(Acme, id));
    }

    [Fact]
    public async Task A_second_account_with_the_same_link_is_refused()
    {
        await using var app = await StartAsync(InvitationAcceptance.AnyoneWithLink);
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var token = await app.InviteAsync(admin, NewEmail(), ["auditor"]);
        using var first = app.App.CreateBrowser();
        using var second = app.App.CreateBrowser();
        var late = NewEmail();
        var answer = await app.StartAcceptingAsync(second, token, InvitationApp.Person(late));

        Assert.Equal("/", await app.AcceptAsync(first, token, InvitationApp.Person(NewEmail())));

        await AssertRefusedAsync(app, second, answer, late);
        using var opened = await InvitationApp.OpenAsync(second, token);
        await opened.AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Of_two_accounts_that_accept_at_the_same_moment_one_gets_in()
    {
        await using var app = await StartAsync(InvitationAcceptance.AnyoneWithLink);
        using var admin = await app.SignInAsAsync(Acme, "admin");
        for (var round = 0; round < 5; round++)
        {
            var token = await app.InviteAsync(admin, NewEmail(), ["auditor"]);
            using var one = app.App.CreateBrowser();
            using var two = app.App.CreateBrowser();
            var (first, second) = (NewEmail(), NewEmail());
            var firstAnswer = await app.StartAcceptingAsync(one, token, InvitationApp.Person(first));
            var secondAnswer = await app.StartAcceptingAsync(two, token, InvitationApp.Person(second));

            var ends = await Task.WhenAll(
                Task.Run(() => InvitationApp.FinishAcceptingAsync(one, firstAnswer), Cancel),
                Task.Run(() => InvitationApp.FinishAcceptingAsync(two, secondAnswer), Cancel));

            Assert.Single(ends, "/");
            Assert.Equal(
                1,
                await app.UsersWithEmailAsync(first) + await app.UsersWithEmailAsync(second));
        }
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("withdrawn")]
    [InlineData("replaced")]
    [InlineData("unknown")]
    public async Task A_link_that_stopped_is_refused_with_the_same_message(string reason)
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var email = NewEmail();
        var token = await app.InviteAsync(admin, email, ["auditor"]);
        using var browser = app.App.CreateBrowser();
        var answer = await app.StartAcceptingAsync(browser, token, InvitationApp.Person(email));
        var id = (await InvitationApp.FindAsync(admin, email)).InvitationId;
        if (reason == "expired")
        {
            app.App.Time.Advance(TimeSpan.FromDays(7));
        }
        else if (reason == "unknown")
        {
            token = InvitationToken.Create();
        }
        else
        {
            using var changed = reason == "withdrawn"
                ? await InvitationApp.WithdrawAsync(admin, id)
                : await InvitationApp.SendAgainAsync(admin, id);
            await changed.AssertStatusAsync(HttpStatusCode.NoContent);
        }

        using var opened = await InvitationApp.OpenAsync(browser, token);

        await opened.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains(
            "\"code\":\"identity.invitation-invalid\"",
            await opened.Content.ReadAsStringAsync(Cancel),
            StringComparison.Ordinal);
        if (reason is "withdrawn" or "replaced")
            await AssertRefusedAsync(app, browser, answer, email);
        if (reason == "replaced")
        {
            using var other = app.App.CreateBrowser();
            Assert.Equal("/", await app.AcceptAsync(other, app.TokenOf(email), InvitationApp.Person(email)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_the_verified_invited_address_can_accept_when_the_app_says_so(bool isOther)
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var email = NewEmail();
        var token = await app.InviteAsync(admin, email, ["auditor"]);
        using var wrong = app.App.CreateBrowser();
        var used = isOther ? NewEmail() : email;

        var answer = await app.StartAcceptingAsync(wrong, token, InvitationApp.Person(used, isVerified: isOther));

        await AssertRefusedAsync(app, wrong, answer, used);
        using var right = app.App.CreateBrowser();
        Assert.Equal("/", await app.AcceptAsync(right, token, InvitationApp.Person(email.ToUpperInvariant())));
    }

    [Fact]
    public async Task Anyone_with_the_link_can_accept_when_the_app_says_so()
    {
        await using var app = await StartAsync(InvitationAcceptance.AnyoneWithLink);
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var token = await app.InviteAsync(admin, NewEmail(), ["auditor"]);
        using var browser = app.App.CreateBrowser();

        Assert.Equal("/", await app.AcceptAsync(browser, token, InvitationApp.Person(NewEmail(), isVerified: false)));
    }

    [Fact]
    public async Task Without_the_link_the_invited_person_stays_out()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var email = NewEmail();
        await app.InviteAsync(admin, email, ["auditor"]);
        using var browser = app.App.CreateBrowser();

        using var callback = await app.App.SignInAsync(browser, InvitationApp.Person(email), Acme);

        Assert.Equal(BffDefaults.TenantNoAccessPath, callback.Headers.Location?.ToString());
        Assert.Equal(0, await app.UsersWithEmailAsync(email));
    }

    [Fact]
    public async Task With_roles_from_the_provider_an_invitation_only_lets_the_person_in()
    {
        await using var app = await InvitationApp.StartAsync(
            database.Database.ConnectionString,
            hasProviderRoles: true);
        using var admin = await app.SignInAsAsync(Acme, "inviter");
        var email = NewEmail();
        using var refused = await InvitationApp.TryInviteAsync(admin, email, ["auditor"]);
        await refused.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        var token = await app.InviteAsync(admin, email, []);
        using var browser = app.App.CreateBrowser();

        Assert.Equal("/", await app.AcceptAsync(
            browser,
            token,
            InvitationApp.Person(email) with { Roles = ["auditor"] }));

        Assert.Equal(["auditor"], await app.RolesOfAsync(Acme, await InvitationApp.IdOfAsync(browser)));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@contoso.test";

    private static async Task AssertRefusedAsync(
        InvitationApp app,
        Browser browser,
        FakeOidcAuthorization answer,
        string email)
    {
        var end = await InvitationApp.FinishAcceptingAsync(browser, answer);

        Assert.Equal(Refused, end);
        using var me = await browser.FetchAsync("/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(0, await app.UsersWithEmailAsync(email));
    }

    private Task<InvitationApp> StartAsync(
        InvitationAcceptance acceptedBy = InvitationAcceptance.OnlyInvitedAddress) =>
        InvitationApp.StartAsync(database.Database.ConnectionString, acceptedBy);
}
