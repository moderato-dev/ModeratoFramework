using System.Net;

namespace Moderato.Modules.Identity.AccountMail.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingTheEmailAddressByMail(
    MailDatabase database
) : IClassFixture<MailDatabase>
{
    [Fact]
    public async Task The_new_address_gets_a_mail_and_the_account_keeps_its_address_until_the_link_is_opened()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        var id = await app.AddLocalAccountAsync("old@contoso.test");
        using var browser = await app.SignInAsync("old@contoso.test");

        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "new@contoso.test", currentPassword = MailApp.Password });

        await asked.AssertStatusAsync(HttpStatusCode.NoContent);
        var mail = Assert.Single(app.Mails.Queued);
        Assert.Equal(("identity.confirm-new-email", "new@contoso.test"), (mail.Template, mail.Recipient.Address));
        Assert.Equal("old@contoso.test", (await app.FindAsync(id)).Email);
    }

    [Fact]
    public async Task The_link_makes_the_new_address_the_account_address_and_confirms_it()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        var id = await app.AddLocalAccountAsync("confirm@contoso.test");
        using var browser = await app.SignInAsync("confirm@contoso.test");
        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "confirmed@contoso.test", currentPassword = MailApp.Password });
        var query = MailLink.QueryOf(Assert.Single(app.Mails.Queued));
        using var visitor = app.Visitor();

        using var confirmed = await MailApp.PostAsync(visitor, "/email/confirm", Confirm(query));
        using var again = await MailApp.PostAsync(visitor, "/email/confirm", Confirm(query));

        await confirmed.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.BadRequest);
        var user = await app.FindAsync(id);
        Assert.Equal(("confirmed@contoso.test", true), (user.Email, user.EmailConfirmed));
        using var signedIn = await app.SignInAsync("confirmed@contoso.test");
    }

    [Theory]
    [InlineData("apostrophe@contoso.test", "o'brien@contoso.test")]
    [InlineData("accent@contoso.test", "ren\u00e9@contoso.test")]
    public async Task An_address_with_other_characters_than_a_plain_user_name_becomes_the_user_name_too(
        string address,
        string newAddress)
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        var id = await app.AddLocalAccountAsync(address);
        using var browser = await app.SignInAsync(address);
        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = newAddress, currentPassword = MailApp.Password });
        var query = MailLink.QueryOf(Assert.Single(app.Mails.Queued));
        using var visitor = app.Visitor();

        using var confirmed = await MailApp.PostAsync(visitor, "/email/confirm", Confirm(query));

        await confirmed.AssertStatusAsync(HttpStatusCode.NoContent);
        var user = await app.FindAsync(id);
        Assert.Equal((newAddress, newAddress), (user.Email, user.UserName));
        using var signedIn = await app.SignInAsync(newAddress);
    }

    [Fact]
    public async Task The_account_page_offers_it_to_a_local_account_only_with_this_package()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await using var without = await MailApp.StartAsync(database.Database.ConnectionString, hasAccountMails: false);
        await app.AddLocalAccountAsync("offered@contoso.test");

        Assert.True(await CanChangeEmailAsync(app));
        Assert.False(await CanChangeEmailAsync(without));
    }

    [Fact]
    public async Task The_user_name_of_another_account_is_taken_too()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("named@contoso.test", email: "elsewhere@contoso.test");
        await app.AddLocalAccountAsync("asker3@contoso.test");
        using var browser = await app.SignInAsync("asker3@contoso.test");

        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "named@contoso.test", currentPassword = MailApp.Password });

        await asked.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Empty(app.Mails.Queued);
    }

    [Fact]
    public async Task A_link_for_another_address_changes_nothing()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        var id = await app.AddLocalAccountAsync("other@contoso.test");
        using var browser = await app.SignInAsync("other@contoso.test");
        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "mine@contoso.test", currentPassword = MailApp.Password });
        var query = MailLink.QueryOf(Assert.Single(app.Mails.Queued));
        using var visitor = app.Visitor();

        using var confirmed = await MailApp.PostAsync(
            visitor,
            "/email/confirm",
            new { userId = id, newEmail = "someone-else@contoso.test", token = query["token"] });

        await confirmed.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Equal("other@contoso.test", (await app.FindAsync(id)).Email);
    }

    [Fact]
    public async Task A_wrong_password_sends_no_mail()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("password@contoso.test");
        using var browser = await app.SignInAsync("password@contoso.test");

        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "x@contoso.test", currentPassword = "Wrong-password-1" });

        await asked.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Empty(app.Mails.Queued);
    }

    [Fact]
    public async Task The_address_of_another_account_gets_no_mail_and_the_same_answer()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("taken@contoso.test");
        await app.AddLocalAccountAsync("asker@contoso.test");
        using var browser = await app.SignInAsync("asker@contoso.test");

        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "taken@contoso.test", currentPassword = MailApp.Password });

        await asked.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Empty(app.Mails.Queued);
    }

    [Fact]
    public async Task An_address_that_a_provider_account_has_is_taken_for_the_request_without_an_error()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("asker2@contoso.test");
        await app.AddProviderAccountAsync("provided@contoso.test");
        await app.AddLocalAccountAsync("provided@contoso.test");
        using var browser = await app.SignInAsync("asker2@contoso.test");

        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "provided@contoso.test", currentPassword = MailApp.Password });

        await asked.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Empty(app.Mails.Queued);
    }

    [Fact]
    public async Task An_address_taken_after_the_mail_cannot_be_confirmed_by_the_second_account()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("first@contoso.test");
        var second = await app.AddLocalAccountAsync("second@contoso.test");
        using var firstBrowser = await app.SignInAsync("first@contoso.test");
        using var secondBrowser = await app.SignInAsync("second@contoso.test");
        var body = new { newEmail = "wanted@contoso.test", currentPassword = MailApp.Password };
        using var askedFirst = await MailApp.PostAsync(firstBrowser, "/email", body);
        using var askedSecond = await MailApp.PostAsync(secondBrowser, "/email", body);
        var queries = app.Mails.Queued.Select(MailLink.QueryOf).ToList();
        using var visitor = app.Visitor();

        using var first = await MailApp.PostAsync(visitor, "/email/confirm", Confirm(queries[0]));
        using var late = await MailApp.PostAsync(visitor, "/email/confirm", Confirm(queries[1]));

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await late.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Equal("second@contoso.test", (await app.FindAsync(second)).Email);
    }

    [Fact]
    public async Task The_mail_is_saved_encrypted_in_the_identity_outbox()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString, hasRecordedMail: false);
        await app.AddLocalAccountAsync("outbox-old@contoso.test");
        using var browser = await app.SignInAsync("outbox-old@contoso.test");

        using var asked = await MailApp.PostAsync(
            browser,
            "/email",
            new { newEmail = "outbox-new@contoso.test", currentPassword = MailApp.Password });

        await asked.AssertStatusAsync(HttpStatusCode.NoContent);
        var row = Assert.Single(await database.Database.ReadOutboxAsync("identity", "identity.mail-queued.v1", Cancel));
        Assert.DoesNotContain(
            "outbox-new@contoso.test",
            row.Body.GetProperty("payload").GetString()!,
            StringComparison.Ordinal);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static object Confirm(Dictionary<string, string> query) =>
        new { userId = Guid.Parse(query["userId"]), newEmail = query["newEmail"], token = query["token"] };

    private static async Task<bool> CanChangeEmailAsync(MailApp app)
    {
        using var browser = await app.SignInAsync("offered@contoso.test");
        using var account = await browser.FetchAsync("/api/moderato/identity/account");
        return (await account.JsonAsync()).GetProperty("canChangeEmail").GetBoolean();
    }
}
