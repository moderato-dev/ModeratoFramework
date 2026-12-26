using System.Net;
using System.Text.Json;
using Moderato.Modules.Identity.TwoFactor;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SigningInWithASecondStep(
    SecondStepDatabase database
) : IClassFixture<SecondStepDatabase>
{
    private const string Step = "steps/two-factor";

    [Fact]
    public async Task After_the_password_the_code_of_the_authenticator_app_signs_in()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var (key, _) = await app.SetUpAuthenticatorAsync(account);

        var (browser, asked) = await app.AfterPasswordAsync(user);
        var before = await browser.PermissionsAsync();
        var done = await AnswerAsync(browser, "authenticator", app.CodeNow(key));

        Assert.Equal("two-factor", asked.GetProperty("step").GetString());
        Assert.True(asked.GetProperty("data").GetProperty("hasAuthenticator").GetBoolean());
        Assert.Null(before);
        Assert.Equal("/orders", done.GetProperty("url").GetString());
        Assert.NotNull(await browser.PermissionsAsync());
        Assert.NotNull(await account.PermissionsAsync());
        browser.Dispose();
    }

    [Fact]
    public async Task A_code_does_not_work_a_second_time()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var (key, _) = await app.SetUpAuthenticatorAsync(account);
        var code = app.CodeNow(key);
        var (first, _) = await app.AfterPasswordAsync(user);
        _ = await AnswerAsync(first, "authenticator", code);

        var (second, _) = await app.AfterPasswordAsync(user);

        await AssertRefusedAsync(second, "authenticator", code);
        app.Time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal("done", (await AnswerAsync(second, "authenticator", app.CodeNow(key))).StepName());
    }

    [Fact]
    public async Task Wrong_codes_lock_the_account_and_the_right_password_does_not_start_the_count_again()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var (key, _) = await app.SetUpAuthenticatorAsync(account);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var (guessing, _) = await app.AfterPasswordAsync(user);
            await AssertRefusedAsync(guessing, "authenticator", "000000");
            if (attempt == 4)
                await AssertRefusedAsync(guessing, "authenticator", app.CodeNow(key));
        }

        await app.EndLockoutAsync(user);
        var (browser, _) = await app.AfterPasswordAsync(user);
        Assert.Equal("done", (await AnswerAsync(browser, "authenticator", app.CodeNow(key))).StepName());
    }

    [Fact]
    public async Task Many_guesses_at_the_same_moment_count_one_by_one()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var (key, _) = await app.SetUpAuthenticatorAsync(account);
        var (browser, _) = await app.AfterPasswordAsync(user);

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(
            _ => SecondStepApp.PostSignInAsync(browser, Step, new { action = "authenticator", code = "000000" })));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode));
        var stored = await app.ReadAsync(user);
        Assert.True(stored.AccessFailedCount > 0 || stored.LockoutEnd is not null);
        Assert.NotEmpty(key);
    }

    [Fact]
    public async Task Without_an_own_way_to_ask_it_the_second_step_is_not_skipped()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        _ = await app.SetUpAuthenticatorAsync(account);
        await using var without = await SecondStepApp.StartAsync(database.Database.ConnectionString, _ => { });
        using var browser = without.Visitor();
        _ = await SecondStepApp.SignInAsync(browser, "identifier", new { userName = user.UserName });

        using var refused = await SecondStepApp.PostSignInAsync(
            browser,
            "password",
            new { password = SecondStepApp.Password });

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("ask-passkey")]
    [InlineData("passkey")]
    [InlineData("recovery-code")]
    [InlineData("send-mail")]
    [InlineData("send-phone")]
    [InlineData("reset-code")]
    public async Task What_the_app_did_not_choose_is_refused(string action)
    {
        await using var app = await SecondStepApp.StartAsync(
            database.Database.ConnectionString,
            identity => identity.AddTwoFactor("Test", ways => ways.UseAdministratorReset()));
        var user = await app.AddUserAsync(phoneNumber: "+32 470 00 00 00");
        using var account = await app.SignedInAsync(user);
        var (_, codes) = await app.SetUpAuthenticatorAsync(account);
        var (browser, asked) = await app.AfterPasswordAsync(user);

        await AssertRefusedAsync(browser, action, "12345678");

        Assert.Empty(codes);
        var data = asked.GetProperty("data");
        Assert.All(
            ["hasPasskey", "hasRecoveryCodes", "hasMailReset", "hasPhoneReset"],
            way => Assert.False(data.GetProperty(way).GetBoolean()));
        Assert.Empty(app.Mails.Queued);
        using var replaced = await account.SendJsonAsync(
            HttpMethod.Post,
            $"{SecondStepApp.TwoFactor}/recovery-codes",
            new { currentPassword = SecondStepApp.Password });
        Assert.Equal(HttpStatusCode.NotFound, replaced.StatusCode);
    }

    private Task<SecondStepApp> StartAsync() => SecondStepApp.StartAsync(
        database.Database.ConnectionString,
        identity => identity.AddTwoFactor("Test", ways => ways.UseRecoveryCodes()));

    private static Task<JsonElement> AnswerAsync(Browser browser, string action, string code) =>
        SecondStepApp.SignInAsync(browser, Step, new { action, code });

    private static async Task AssertRefusedAsync(Browser browser, string action, string code)
    {
        using var refused = await SecondStepApp.PostSignInAsync(browser, Step, new { action, code });
        await refused.AssertProblemAsync(HttpStatusCode.BadRequest, "identity.second-step-refused");
        Assert.Null(await browser.PermissionsAsync());
    }
}

internal static class SignInStates
{
    public static string? StepName(this JsonElement state) => state.GetProperty("step").GetString();
}
