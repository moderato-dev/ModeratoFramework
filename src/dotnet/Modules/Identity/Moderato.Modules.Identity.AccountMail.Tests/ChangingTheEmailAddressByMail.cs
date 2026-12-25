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

    private static object Confirm(Dictionary<string, string> query) =>
        new { userId = Guid.Parse(query["userId"]), newEmail = query["newEmail"], token = query["token"] };
}
