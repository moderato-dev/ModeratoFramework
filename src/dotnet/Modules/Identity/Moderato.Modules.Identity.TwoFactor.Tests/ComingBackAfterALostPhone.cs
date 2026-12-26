using System.Net;
using System.Text.Json;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.TwoFactor;

namespace Moderato.Modules.Identity.Tests;

// Each way back on its own, and together: the app chooses.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ComingBackAfterALostPhone(
    SecondStepDatabase database
) : IClassFixture<SecondStepDatabase>
{
    private const string Step = "steps/two-factor";
    private const string SetUp = "steps/set-up-two-factor";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void The_app_chooses_at_least_one_way()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => new IdentityModuleBuilder().AddTwoFactor("Test", _ => { }));

        Assert.Contains("UseRecoveryCodes()", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_recovery_code_signs_in_once()
    {
        await using var app = await StartAsync(ways => ways.UseRecoveryCodes());
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var (_, codes) = await app.SetUpAuthenticatorAsync(account);

        var (first, asked) = await app.AfterPasswordAsync(user);
        var done = await AnswerAsync(first, "recovery-code", codes[0]);
        var (second, _) = await app.AfterPasswordAsync(user);

        Assert.True(asked.GetProperty("data").GetProperty("hasRecoveryCodes").GetBoolean());
        Assert.Equal("done", done.StepName());
        await AssertRefusedAsync(second, "recovery-code", codes[0]);
        Assert.Equal(9, (await StateAsync(account)).GetProperty("recoveryCodesLeft").GetInt32());
        Assert.Contains("audit.security.recovery-code-used", await EventsAsync(user.Id));
    }

    [Fact]
    public async Task New_recovery_codes_stop_the_old_ones_and_need_the_password()
    {
        await using var app = await StartAsync(ways => ways.UseRecoveryCodes());
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var (_, old) = await app.SetUpAuthenticatorAsync(account);
        const string path = $"{SecondStepApp.TwoFactor}/recovery-codes";

        using var refused = await account.SendJsonAsync(HttpMethod.Post, path, new { currentPassword = "wrong" });
        var made = await SecondStepApp.PostAsync(account, path, new { currentPassword = SecondStepApp.Password });
        var (browser, _) = await app.AfterPasswordAsync(user);

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
        await AssertRefusedAsync(browser, "recovery-code", old[1]);
        var code = made.GetProperty("recoveryCodes")[0].GetString()!;
        Assert.Equal("done", (await AnswerAsync(browser, "recovery-code", code)).StepName());
        Assert.All(
            await database.Database.ReadOutboxAsync("identity", cancellationToken: Cancel),
            message => Assert.DoesNotContain(code, message.Body.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_code_by_mail_resets_the_second_step_and_the_user_sets_up_a_new_one()
    {
        await using var app = await StartAsync(ways => ways.UseMailReset().UseRecoveryCodes());
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        _ = await app.SetUpAuthenticatorAsync(account);
        var (browser, _) = await app.AfterPasswordAsync(user);

        var sent = await AnswerAsync(browser, "send-mail");
        var next = await AnswerAsync(browser, "reset-code", app.Mails.LastCode());
        var elsewhere = await account.PermissionsAsync();
        var asked = (await SecondStepApp.SignInAsync(browser, SetUp, new { action = "ask-authenticator" }))
            .GetProperty("data");
        var key = AuthenticatorApp.KeyOf(asked.GetProperty("key").GetString()!);
        var shown = await SecondStepApp.SignInAsync(
            browser,
            SetUp,
            new { action = "authenticator", code = app.CodeNow(key) });
        var before = await browser.PermissionsAsync();
        var done = await SecondStepApp.SignInAsync(browser, SetUp, new { action = "continue" });

        Assert.Equal("mail", sent.GetProperty("data").GetProperty("codeSentBy").GetString());
        Assert.Equal("set-up-two-factor", next.StepName());
        Assert.Null(elsewhere);
        Assert.Equal(10, shown.GetProperty("data").GetProperty("recoveryCodes").GetArrayLength());
        Assert.Null(before);
        Assert.Equal("done", done.StepName());
        Assert.NotNull(await browser.PermissionsAsync());
        Assert.True((await app.ReadAsync(user)).TwoFactorEnabled);
        Assert.Equal("identity.two-factor-was-reset", app.Mails.Queued[^1].Template);
        Assert.Contains("audit.security.two-factor-reset", await EventsAsync(user.Id));
    }

    [Fact]
    public async Task The_code_by_mail_works_ten_minutes_and_is_sent_once_a_minute()
    {
        await using var app = await StartAsync(ways => ways.UseMailReset());
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        _ = await app.SetUpAuthenticatorAsync(account);
        var (browser, _) = await app.AfterPasswordAsync(user);
        _ = await AnswerAsync(browser, "send-mail");

        using var tooSoon = await SecondStepApp.PostSignInAsync(browser, Step, new { action = "send-mail" });
        app.Time.Advance(TimeSpan.FromMinutes(11));

        await tooSoon.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.reset-code-too-soon");
        await AssertRefusedAsync(browser, "reset-code", app.Mails.LastCode());
    }

    [Fact]
    public async Task A_code_by_phone_goes_only_to_a_confirmed_number()
    {
        await using var app = await StartAsync(ways => ways.UsePhoneReset<TestPhone>());
        var user = await app.AddUserAsync(phoneNumber: "+32 470 00 00 00");
        var other = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var otherAccount = await app.SignedInAsync(other);
        _ = await app.SetUpAuthenticatorAsync(account);
        _ = await app.SetUpAuthenticatorAsync(otherAccount);
        var (browser, _) = await app.AfterPasswordAsync(user);
        var (without, _) = await app.AfterPasswordAsync(other);

        _ = await AnswerAsync(browser, "send-phone");
        var next = await AnswerAsync(browser, "reset-code", Assert.Single(app.Phone.Sent).Code);

        Assert.Equal("set-up-two-factor", next.StepName());
        await AssertRefusedAsync(without, "send-phone", "");
        Assert.Empty(app.Mails.Queued);
    }

    [Fact]
    public async Task An_administrator_with_the_permission_resets_it_and_the_person_gets_a_mail()
    {
        await using var app = await StartAsync(ways => ways.UseAdministratorReset());
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        _ = await app.SetUpAuthenticatorAsync(account);
        using var admin = await app.SignedInAsync(await app.AddUserAsync("admin"));
        using var reader = await app.SignedInAsync(await app.AddUserAsync("reader"));
        var path = $"{SecondStepApp.Users}/{user.Id}/two-factor/reset";

        using var refused = await reader.SendJsonAsync(HttpMethod.Post, path);
        using var reset = await admin.SendJsonAsync(HttpMethod.Post, path);
        using var again = await admin.SendJsonAsync(HttpMethod.Post, path);
        var (_, next) = await app.AfterPasswordAsync(user);

        await refused.AssertStatusAsync(HttpStatusCode.Forbidden);
        await reset.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.two-factor-off");
        Assert.Null(await account.PermissionsAsync());
        Assert.Equal("set-up-two-factor", next.StepName());
        var mail = Assert.Single(app.Mails.Queued);
        Assert.Equal(("identity.two-factor-was-reset", user.Email), (mail.Template, mail.Recipient.Address));
        Assert.Contains("audit.security.two-factor-reset", await EventsAsync(user.Id));
    }

    [Fact]
    public async Task An_administrator_does_not_reset_the_own_second_step()
    {
        await using var app = await StartAsync(ways => ways.UseAdministratorReset());
        var user = await app.AddUserAsync("admin");
        using var admin = await app.SignedInAsync(user);
        _ = await app.SetUpAuthenticatorAsync(admin);

        using var refused = await admin.SendJsonAsync(
            HttpMethod.Post,
            $"{SecondStepApp.Users}/{user.Id}/two-factor/reset");

        await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.own-second-step");
    }

    [Fact]
    public async Task Without_that_way_the_reset_of_the_administrator_does_not_exist()
    {
        await using var app = await StartAsync(ways => ways.UseRecoveryCodes());
        var user = await app.AddUserAsync();
        using var admin = await app.SignedInAsync(await app.AddUserAsync("admin"));

        using var missing = await admin.SendJsonAsync(
            HttpMethod.Post,
            $"{SecondStepApp.Users}/{user.Id}/two-factor/reset");
        using var access = await admin.FetchAsync($"{SecondStepApp.Users}/access");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.False((await access.JsonAsync()).GetProperty("canResetTwoFactor").GetBoolean());
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task The_host_warns_when_the_mailbox_alone_gives_access(
        bool hasPasswordMails,
        bool hasMailReset,
        bool isWarned)
    {
        await using var app = await SecondStepApp.StartAsync(database.Database.ConnectionString, identity =>
        {
            if (hasPasswordMails)
                identity.AddAccountMails();
            identity.AddTwoFactor("Test", ways => _ = hasMailReset ? ways.UseMailReset() : ways.UseRecoveryCodes());
        });

        Assert.Equal(
            isWarned,
            app.Logs.Messages.Any(message => message.Contains("the mailbox", StringComparison.Ordinal)));
    }

    private Task<SecondStepApp> StartAsync(Action<TwoFactorWaysBackBuilder> ways) => SecondStepApp.StartAsync(
        database.Database.ConnectionString,
        identity => identity.AddTwoFactor("Test", ways));

    private async Task<IReadOnlyList<string?>> EventsAsync(Guid user) =>
    [
        .. (await database.Database.ReadOutboxAsync("identity", cancellationToken: Cancel))
            .Select(message => message.Body)
            .Where(body => body.TryGetProperty("entityId", out var id) && id.GetString() == user.ToString())
            .Select(body => body.GetProperty("scopeKey").GetString()),
    ];

    private static async Task<JsonElement> StateAsync(Browser account)
    {
        using var response = await account.FetchAsync(SecondStepApp.TwoFactor);
        return await response.JsonAsync();
    }

    private static Task<JsonElement> AnswerAsync(Browser browser, string action, string? code = null) =>
        SecondStepApp.SignInAsync(browser, Step, new { action, code });

    private static async Task AssertRefusedAsync(Browser browser, string action, string code)
    {
        using var refused = await SecondStepApp.PostSignInAsync(browser, Step, new { action, code });
        await refused.AssertProblemAsync(HttpStatusCode.BadRequest, "identity.second-step-refused");
        Assert.Null(await browser.PermissionsAsync());
    }
}
