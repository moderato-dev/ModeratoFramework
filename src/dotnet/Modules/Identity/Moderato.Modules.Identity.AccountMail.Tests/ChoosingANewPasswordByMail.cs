using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.Auditing.Abstractions;
using Moderato.Mail.Abstractions;

namespace Moderato.Modules.Identity.AccountMail.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChoosingANewPasswordByMail(
    MailDatabase database
) : IClassFixture<MailDatabase>
{
    private const string NewPassword = "Battery-staple-2";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_local_account_gets_a_mail_with_a_link_to_the_reset_page_of_the_app()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("forgot@contoso.test");

        var (_, mail) = await AskAsync(app, "forgot@contoso.test");

        Assert.Equal(("identity.reset-password", "forgot@contoso.test"), (mail!.Template, mail.Recipient.Address));
        var link = MailLink.Of(mail);
        Assert.Equal("https://app.test/account/reset-password", link.GetLeftPart(UriPartial.Path));
        Assert.Contains("userId", MailLink.QueryOf(mail));
    }

    [Theory]
    [InlineData("https://localhost/t/acme", "https://app.test/t/acme/account/reset-password")]
    [InlineData("https://acme.app.test", "https://acme.app.test/account/reset-password")]
    [InlineData("https://evil.test", "https://app.test/account/reset-password")]
    public async Task The_link_keeps_the_tenant_of_the_address_and_no_other_host(string address, string page)
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString, tenantPath: "/t/acme");
        var email = $"{Guid.NewGuid():N}@contoso.test";
        await app.AddLocalAccountAsync(email);
        using var visitor = app.Visitor();

        using var asked = await MailApp.PostAsync(visitor, "/forgot-password", new { email }, address);

        await asked.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(page, MailLink.Of(Assert.Single(app.Mails.Queued)).GetLeftPart(UriPartial.Path));
    }

    [Fact]
    public async Task The_answer_takes_as_long_for_an_unknown_address_as_for_a_known_one()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("timed@contoso.test");

        var known = Stopwatch.StartNew();
        await AskAsync(app, "timed@contoso.test");
        known.Stop();
        var unknown = Stopwatch.StartNew();
        await AskAsync(app, "stranger@contoso.test");
        unknown.Stop();

        Assert.True(known.Elapsed > TimeSpan.FromSeconds(0.9), $"known: {known.Elapsed}");
        Assert.True(unknown.Elapsed > TimeSpan.FromSeconds(0.9), $"unknown: {unknown.Elapsed}");
    }

    [Fact]
    public async Task The_sign_in_page_links_to_the_forgot_password_page_only_with_this_package()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await using var without = await MailApp.StartAsync(database.Database.ConnectionString, hasAccountMails: false);

        Assert.Equal("/account/forgot-password?returnUrl=%2Forders", await ForgotPasswordUrlAsync(app));
        Assert.Null(await ForgotPasswordUrlAsync(without));
    }

    [Fact]
    public async Task An_unknown_address_gets_the_same_answer_and_no_mail()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);

        var (status, mail) = await AskAsync(app, "nobody@contoso.test");

        Assert.Equal((HttpStatusCode.NoContent, null), (status, mail));
    }

    [Fact]
    public async Task An_account_without_a_password_gets_no_mail()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("nopassword@contoso.test", hasPassword: false);

        var (status, mail) = await AskAsync(app, "nopassword@contoso.test");

        Assert.Equal((HttpStatusCode.NoContent, null), (status, mail));
    }

    [Fact]
    public async Task The_link_chooses_a_new_password_once_and_ends_the_sessions_of_the_user()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync("reset@contoso.test");
        using var open = await app.SignInAsync("reset@contoso.test");
        var (_, mail) = await AskAsync(app, "reset@contoso.test");
        var query = MailLink.QueryOf(mail!);

        using var visitor = app.Visitor();
        using var reset = await MailApp.PostAsync(visitor, "/reset-password", Reset(query, NewPassword));
        using var again = await MailApp.PostAsync(visitor, "/reset-password", Reset(query, "Another-pass-3"));

        await reset.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.BadRequest);
        using var signedIn = await app.SignInAsync("reset@contoso.test", NewPassword);
        using var ended = await open.FetchAsync("/api/moderato/identity/account");
        Assert.Equal(HttpStatusCode.Unauthorized, ended.StatusCode);
    }

    [Fact]
    public async Task A_wrong_token_changes_nothing()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        var id = await app.AddLocalAccountAsync("wrong@contoso.test");
        using var visitor = app.Visitor();

        using var reset = await MailApp.PostAsync(
            visitor,
            "/reset-password",
            new { userId = id, token = "not-a-token", newPassword = NewPassword });

        await reset.AssertStatusAsync(HttpStatusCode.BadRequest);
        using var signedIn = await app.SignInAsync("wrong@contoso.test");
    }

    [Theory]
    [InlineData("abc", "PasswordTooShort")]
    [InlineData("P@ssw0rd", "PasswordBreached")]
    public async Task A_new_password_that_breaks_the_rules_is_refused_and_the_link_stays_valid(
        string password,
        string brokenRule)
    {
        var email = $"{brokenRule}@contoso.test";
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddLocalAccountAsync(email);
        var (_, mail) = await AskAsync(app, email);
        var query = MailLink.QueryOf(mail!);
        using var visitor = app.Visitor();
        using var rules = await visitor.FetchAsync("/api/moderato/identity/account/reset-password");
        Assert.Equal(6, (await rules.JsonAsync()).GetProperty("minLength").GetInt32());

        using var weak = await MailApp.PostAsync(visitor, "/reset-password", Reset(query, password));
        using var strong = await MailApp.PostAsync(visitor, "/reset-password", Reset(query, NewPassword));

        await weak.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains(
            brokenRule,
            (await weak.JsonAsync()).GetProperty("parameters").GetProperty("rules").EnumerateArray().Select(
                rule => rule.GetString()));
        await strong.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task A_provider_and_a_local_account_on_one_address_get_the_same_answer_and_the_local_one_a_mail()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        await app.AddProviderAccountAsync("shared@contoso.test");
        await app.AddLocalAccountAsync("shared@contoso.test");

        var (status, mail) = await AskAsync(app, "shared@contoso.test");

        Assert.Equal(HttpStatusCode.NoContent, status);
        Assert.Equal("identity.reset-password", mail!.Template);
    }

    [Fact]
    public async Task A_new_password_by_mail_is_recorded_as_a_security_event_of_the_user()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);
        var id = await app.AddLocalAccountAsync("audited@contoso.test");
        var (_, mail) = await AskAsync(app, "audited@contoso.test");
        using var visitor = app.Visitor();

        using var reset = await MailApp.PostAsync(
            visitor,
            "/reset-password",
            Reset(MailLink.QueryOf(mail!), NewPassword));

        await reset.AssertStatusAsync(HttpStatusCode.NoContent);
        var record = Assert.Single(
            await database.Database.ReadOutboxAsync("identity", "identity.audit-recorded.v1", Cancel),
            message => message.Body.GetProperty("scopeKey").GetString() == SecurityEventKeys.PasswordChanged
                && message.Body.GetProperty("entityId").GetString() == id.ToString());
        Assert.Equal("user", record.Body.GetProperty("entityType").GetString());
    }

    [Fact]
    public async Task The_mail_is_saved_encrypted_in_the_identity_outbox()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString, hasRecordedMail: false);
        await app.AddLocalAccountAsync("outbox-reset@contoso.test");
        using var visitor = app.Visitor();

        using var response = await MailApp.PostAsync(
            visitor,
            "/forgot-password",
            new { email = "outbox-reset@contoso.test" });

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        var row = Assert.Single(await database.Database.ReadOutboxAsync("identity", "identity.mail-queued.v1", Cancel));
        var payload = row.Body.GetProperty("payload").GetString()!;
        Assert.DoesNotContain("outbox-reset@contoso.test", payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_link_lives_one_hour_like_the_mail()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString);

        var identity = app.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;
        var tokens = app.Services.GetRequiredService<IOptions<AccountMailTokenOptions>>().Value;

        Assert.Equal(
            (AccountMailTokenProvider.ProviderName, AccountMailTokenProvider.ProviderName, TimeSpan.FromHours(1)),
            (
                identity.Tokens.PasswordResetTokenProvider,
                identity.Tokens.ChangeEmailTokenProvider,
                tokens.TokenLifespan));
    }

    [Fact]
    public async Task A_host_without_the_package_has_no_reset_endpoint()
    {
        await using var app = await MailApp.StartAsync(database.Database.ConnectionString, hasAccountMails: false);
        using var visitor = app.Visitor();

        using var response = await MailApp.PostAsync(visitor, "/forgot-password", new { email = "a@contoso.test" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static object Reset(Dictionary<string, string> query, string password) =>
        new { userId = Guid.Parse(query["userId"]), token = query["token"], newPassword = password };

    private static async Task<(HttpStatusCode Status, QueuedMail? Mail)> AskAsync(MailApp app, string email)
    {
        using var visitor = app.Visitor();
        var before = app.Mails.Queued.Count;
        using var response = await MailApp.PostAsync(visitor, "/forgot-password", new { email });
        return (response.StatusCode, app.Mails.Queued.Skip(before).SingleOrDefault());
    }

    private static async Task<string?> ForgotPasswordUrlAsync(MailApp app)
    {
        using var visitor = app.Visitor();
        using var asked = await visitor.SendJsonAsync(
            HttpMethod.Post,
            $"{BffDefaults.SignInStepsPath}/identifier",
            new { userName = "ada", returnUrl = "/orders" });
        return (await asked.JsonAsync()).TryGetProperty("forgotPasswordUrl", out var url) ? url.GetString() : null;
    }
}
