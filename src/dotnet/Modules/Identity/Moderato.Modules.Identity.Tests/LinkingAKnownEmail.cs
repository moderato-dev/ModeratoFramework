using System.Net;
using Moderato.AspNetCore.Bff;

namespace Moderato.Modules.Identity.Tests;

// A new login with the address of a user of the tenant: the app chose what happens.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class LinkingAKnownEmail(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private const string Refused = "/sign-in-refused?reason=email-known";

    [Fact]
    public async Task Automatic_the_login_is_of_the_user_at_once_and_the_person_gets_a_mail()
    {
        await using var app = await StartAsync("Automatic");
        var email = LoginsApp.NewEmail();
        var (first, id) = await app.SignedInAsync(LoginsApp.Person(email));

        var (second, page) = await app.SignInAsync(LoginsApp.Person(email.ToUpperInvariant()));

        Assert.Equal("/", page);
        Assert.Equal(id, await InvitationApp.IdOfAsync(second));
        Assert.True(await LoginsApp.IsSignedInAsync(first));
        Assert.Single(app.AddedLoginMails(email));
        Assert.Equal(1, await app.App.UsersWithEmailAsync(email));
    }

    [Theory]
    [InlineData("Refuse", true)]
    [InlineData("Automatic", false)]
    [InlineData("CodeByMail", false)]
    [InlineData("OldSignIn", false)]
    public async Task Refused_or_not_verified_no_link_and_no_second_user(string choice, bool isVerified)
    {
        await using var app = await StartAsync(choice);
        var email = LoginsApp.NewEmail();
        var (_, id) = await app.SignedInAsync(LoginsApp.Person(email));

        var (browser, page) = await app.SignInAsync(LoginsApp.Person(email, isVerified));

        Assert.Equal(Refused, page);
        Assert.False(await LoginsApp.IsSignedInAsync(browser));
        Assert.Equal(1, await app.LoginCountAsync(id));
        Assert.Equal(1, await app.App.UsersWithEmailAsync(email));
        Assert.Empty(app.AddedLoginMails(email));
    }

    [Fact]
    public async Task The_address_that_the_existing_user_never_proved_links_nothing()
    {
        await using var app = await StartAsync("Automatic");
        var email = LoginsApp.NewEmail();
        await app.SignedInAsync(LoginsApp.Person(email, isVerified: false));

        Assert.Equal(Refused, (await app.SignInAsync(LoginsApp.Person(email))).Page);
    }

    [Theory]
    [InlineData("Automatic")]
    [InlineData("CodeByMail")]
    [InlineData("OldSignIn")]
    public async Task A_user_with_a_second_step_gets_no_login_that_goes_around_it(string choice)
    {
        await using var app = await StartAsync(choice);
        var email = LoginsApp.NewEmail();
        var (_, id) = await app.SignedInAsync(LoginsApp.Person(email));
        await app.TurnOnSecondStepAsync(id);

        Assert.Equal(Refused, (await app.SignInAsync(LoginsApp.Person(email))).Page);
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Theory]
    [InlineData("Refuse")]
    [InlineData("Automatic")]
    [InlineData("CodeByMail")]
    [InlineData("OldSignIn")]
    public async Task The_address_of_a_user_of_another_tenant_says_nothing(string choice)
    {
        await using var app = await StartAsync(choice);
        var email = LoginsApp.NewEmail();
        var (_, inAcme) = await app.SignedInAsync(LoginsApp.Person(email));

        var (browser, page) = await app.SignInAsync(
            LoginsApp.Person(email, tenant: TestTenants.Globex),
            TestTenants.Globex);

        Assert.Equal("/", page);
        Assert.NotEqual(inAcme, await InvitationApp.IdOfAsync(browser));
        Assert.Equal(1, await app.LoginCountAsync(inAcme));
    }

    [Theory]
    [InlineData(true, Refused)]
    [InlineData(false, BffDefaults.TenantNoAccessPath)]
    public async Task Who_chooses_the_tenant_learns_nothing_with_an_address_that_is_not_verified(
        bool isVerified,
        string page)
    {
        await using var app = await StartAsync("Refuse");
        var email = LoginsApp.NewEmail();
        await app.SignedInAsync(LoginsApp.Person(email));
        var stranger = LoginsApp.Person(email, isVerified) with { TenantId = null };

        Assert.Equal(page, (await app.SignInAsync(stranger)).Page);
    }

    [Fact]
    public async Task With_the_code_from_the_mail_the_login_is_of_the_user()
    {
        await using var app = await StartAsync("CodeByMail");
        var email = LoginsApp.NewEmail();
        var (_, id) = await app.SignedInAsync(LoginsApp.Person(email));
        var (browser, page) = await app.SignInAsync(LoginsApp.Person(email));
        Assert.StartsWith(BffDefaults.SignInPagePath, page, StringComparison.Ordinal);
        Assert.False(await LoginsApp.IsSignedInAsync(browser));
        var state = await browser.SignInStateAsync();
        Assert.Equal("link-login", state.GetProperty("step").GetString());
        Assert.True(state.GetProperty("data").GetProperty("isCodeNeeded").GetBoolean());

        using var wrong = await LoginsApp.CodeAsync(browser, "not-it");
        await wrong.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Equal(1, await app.LoginCountAsync(id));

        using var right = await LoginsApp.CodeAsync(browser, app.CodeFor(email));

        await right.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(id, await InvitationApp.IdOfAsync(browser));
        Assert.Single(app.AddedLoginMails(email));
    }

    [Fact]
    public async Task A_code_works_ten_minutes_and_a_new_one_replaces_it()
    {
        await using var app = await StartAsync("CodeByMail");
        var email = LoginsApp.NewEmail();
        await app.SignedInAsync(LoginsApp.Person(email));
        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));
        var old = app.CodeFor(email);
        app.App.App.Time.Advance(TimeSpan.FromMinutes(11));
        using var late = await LoginsApp.CodeAsync(browser, old);
        await late.AssertStatusAsync(HttpStatusCode.BadRequest);

        using var asked = await LoginsApp.AnswerAsync(browser, "link-login", new { isNewCodeWanted = true });
        await asked.AssertStatusAsync(HttpStatusCode.OK);

        using var right = await LoginsApp.CodeAsync(browser, app.CodeFor(email));
        await right.AssertStatusAsync(HttpStatusCode.OK);
        Assert.True(await LoginsApp.IsSignedInAsync(browser));
    }

    [Fact]
    public async Task Guessing_the_code_stops_also_in_a_new_browser()
    {
        await using var app = await StartAsync("CodeByMail");
        var email = LoginsApp.NewEmail();
        await app.SignedInAsync(LoginsApp.Person(email));
        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var wrong = await LoginsApp.CodeAsync(browser, "not-it");
            await wrong.AssertStatusAsync(HttpStatusCode.BadRequest);
        }

        var (other, _) = await app.SignInAsync(LoginsApp.Person(email));
        using var limited = await LoginsApp.CodeAsync(other, app.CodeFor(email));

        await limited.AssertStatusAsync(HttpStatusCode.TooManyRequests);
        Assert.False(await LoginsApp.IsSignedInAsync(other));
    }

    [Fact]
    public async Task After_a_sign_in_with_the_old_login_the_new_one_is_of_the_user()
    {
        await using var app = await StartAsync("OldSignIn");
        var email = LoginsApp.NewEmail();
        var old = LoginsApp.Person(email);
        var (_, id) = await app.SignedInAsync(old);
        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));
        var data = (await browser.SignInStateAsync()).GetProperty("data");
        Assert.False(data.GetProperty("isCodeNeeded").GetBoolean());

        Assert.Equal("/", await app.ProviderAsync(browser, data.GetProperty("oldSignInUrl").GetString()!, old));

        Assert.Equal(id, await InvitationApp.IdOfAsync(browser));
        Assert.Equal(2, await app.LoginCountAsync(id));
        Assert.Single(app.AddedLoginMails(email));
    }

    [Fact]
    public async Task Somebody_else_cannot_prove_the_old_login()
    {
        await using var app = await StartAsync("OldSignIn");
        var email = LoginsApp.NewEmail();
        var (_, id) = await app.SignedInAsync(LoginsApp.Person(email));
        var stranger = LoginsApp.Person(LoginsApp.NewEmail());
        await app.SignedInAsync(stranger);
        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));

        var page = await app.ProviderAsync(browser, "/bff/login/prove", stranger);

        Assert.StartsWith(BffDefaults.SignInPagePath, page, StringComparison.Ordinal);
        Assert.True((await browser.SignInStateAsync()).GetProperty("data").GetProperty("isOtherAccount").GetBoolean());
        Assert.False(await LoginsApp.IsSignedInAsync(browser));
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Fact]
    public async Task With_both_asked_the_code_alone_is_not_enough()
    {
        await using var app = await StartAsync("CodeByMail, OldSignIn");
        var email = LoginsApp.NewEmail();
        var old = LoginsApp.Person(email);
        var (_, id) = await app.SignedInAsync(old);
        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));
        using var early = await browser.NavigateAsync("/bff/login/prove");
        Assert.StartsWith(
            BffDefaults.SignInPagePath,
            early.Headers.Location?.ToString(),
            StringComparison.Ordinal);

        using var code = await LoginsApp.CodeAsync(browser, app.CodeFor(email));
        await code.AssertStatusAsync(HttpStatusCode.OK);
        Assert.False(await LoginsApp.IsSignedInAsync(browser));
        Assert.Equal(1, await app.LoginCountAsync(id));

        Assert.Equal("/", await app.ProviderAsync(browser, "/bff/login/prove", old));
        Assert.Equal(id, await InvitationApp.IdOfAsync(browser));
    }

    [Fact]
    public async Task Starting_again_forgets_the_question()
    {
        await using var app = await StartAsync("CodeByMail");
        var email = LoginsApp.NewEmail();
        var (_, id) = await app.SignedInAsync(LoginsApp.Person(email));
        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));

        using var restarted = await browser.SendJsonAsync(HttpMethod.Post, $"{BffDefaults.SignInStepsPath}/restart");
        using var code = await LoginsApp.CodeAsync(browser, app.CodeFor(email));

        Assert.False(await LoginsApp.IsSignedInAsync(browser));
        Assert.Equal(1, await app.LoginCountAsync(id));
    }

    [Fact]
    public async Task In_an_app_for_invited_people_a_known_address_can_link_too()
    {
        await using var app = await StartAsync("CodeByMail", "InviteOnly");
        var email = LoginsApp.NewEmail();
        using var admin = await app.App.SignInAsAsync(LoginsApp.Acme, "admin");
        using var accepted = app.App.App.CreateBrowser();
        var token = await app.App.InviteAsync(admin, email, ["auditor"]);
        Assert.Equal("/", await app.App.AcceptAsync(accepted, token, LoginsApp.Person(email)));

        var (browser, _) = await app.SignInAsync(LoginsApp.Person(email));
        using var code = await LoginsApp.CodeAsync(browser, app.CodeFor(email));

        await code.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            await InvitationApp.IdOfAsync(accepted),
            await InvitationApp.IdOfAsync(browser));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Refuse, Automatic")]
    [InlineData("Automatic, CodeByMail")]
    public async Task Without_one_clear_choice_the_app_does_not_start(string? choice)
    {
        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => StartAsync(choice));

        Assert.Contains($"KnownEmail:{BffDefaults.OpenIdConnectScheme}", failure.Message, StringComparison.Ordinal);
    }

    private Task<LoginsApp> StartAsync(string? choice, string signIn = "Open") =>
        LoginsApp.StartAsync(database.Database.ConnectionString, choice, signIn);
}
