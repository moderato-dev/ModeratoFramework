using System.Net;
using System.Text.Json;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Passkeys;
using Moderato.Modules.Identity.TwoFactor;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UsingPasskeys(
    SecondStepDatabase database
) : IClassFixture<SecondStepDatabase>
{
    private const string Passkeys = "/api/moderato/identity/account/passkeys";
    private const string Step = "steps/two-factor";

    private static readonly object RightPassword = new { currentPassword = SecondStepApp.Password };

    [Fact]
    public async Task A_passkey_signs_in_without_a_password()
    {
        await using var app = await StartAsync(PasskeyUse.SignIn);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var device = new Authenticator();
        _ = await AddAsync(account, device);
        using var browser = app.Visitor();

        var first = await browser.SignInStateAsync();
        var asked = await AskAsync(browser);
        var done = await SecondStepApp.SignInAsync(browser, "passkey", new { credential = device.Get(asked) });

        Assert.True(first.GetProperty("hasPasskeys").GetBoolean());
        Assert.DoesNotContain("allowCredentials\":[{", asked, StringComparison.Ordinal);
        Assert.Equal(("done", "/orders"), (Text(done, "step"), Text(done, "url")));
        Assert.NotNull(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task A_passkey_sign_in_replaces_the_code_of_the_authenticator_app()
    {
        await using var app = await StartAsync(PasskeyUse.SignIn);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var device = new Authenticator();
        _ = await app.SetUpAuthenticatorAsync(account);
        _ = await AddAsync(account, device);
        using var browser = app.Visitor();

        var done = await SecondStepApp.SignInAsync(
            browser,
            "passkey",
            new { credential = device.Get(await AskAsync(browser)) });
        var (_, afterPassword) = await app.AfterPasswordAsync(user);

        Assert.Equal("done", Text(done, "step"));
        Assert.Equal("two-factor", Text(afterPassword, "step"));
        Assert.False(afterPassword.GetProperty("data").GetProperty("hasPasskey").GetBoolean());
    }

    [Fact]
    public async Task An_answer_works_once_and_only_when_the_device_verified_the_user()
    {
        await using var app = await StartAsync(PasskeyUse.SignIn);
        using var account = await app.SignedInAsync(await app.AddUserAsync());
        using var device = new Authenticator();
        using var stranger = new Authenticator();
        _ = await AddAsync(account, device);
        using var browser = app.Visitor();

        var answer = device.Get(await AskAsync(browser));
        _ = await SecondStepApp.SignInAsync(browser, "passkey", new { credential = answer });
        using var other = app.Visitor();
        await AssertRefusedAsync(other, _ => answer);
        await AssertRefusedAsync(other, options => device.Get(options, isUserVerified: false));
        await AssertRefusedAsync(other, options => stranger.Get(options));
        await AssertRefusedAsync(other, _ => "{}");
        using var again = await SecondStepApp.PostSignInAsync(other, "passkey", new { credential = answer });

        await again.AssertProblemAsync(HttpStatusCode.Conflict, BffProblemCodes.SignInStepMismatch);
    }

    [Fact]
    public async Task A_disabled_user_does_not_sign_in_with_a_passkey()
    {
        await using var app = await StartAsync(PasskeyUse.SignIn);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var device = new Authenticator();
        _ = await AddAsync(account, device);
        await app.ChangeAsync(user, stored => stored.IsEnabled = false);
        using var browser = app.Visitor();

        await AssertRefusedAsync(browser, options => device.Get(options));
    }

    [Fact]
    public async Task As_the_second_step_a_passkey_comes_after_the_password()
    {
        await using var app = await StartAsync(PasskeyUse.SecondStep);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var device = new Authenticator();
        var codes = await AddAsync(account, device);

        var (browser, asked) = await app.AfterPasswordAsync(user);
        await AssertStepRefusedAsync(browser, options => device.Get(options, isUserVerified: false));
        var done = await SecondStepApp.SignInAsync(
            browser,
            Step,
            new { action = "passkey", credential = device.Get(await AskStepAsync(browser)) });
        using var withoutPassword = await SecondStepApp.PostSignInAsync(browser, "passkey/options", new { });

        Assert.Equal(10, codes.GetArrayLength());
        Assert.Equal("two-factor", Text(asked, "step"));
        Assert.True(asked.GetProperty("data").GetProperty("hasPasskey").GetBoolean());
        Assert.Equal("done", Text(done, "step"));
        Assert.Equal(HttpStatusCode.NotFound, withoutPassword.StatusCode);
    }

    [Fact]
    public async Task A_passkey_as_the_second_step_clears_the_failed_passwords()
    {
        await using var app = await StartAsync(PasskeyUse.SecondStep);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var device = new Authenticator();
        _ = await AddAsync(account, device);
        using var typo = app.Visitor();
        _ = await SecondStepApp.SignInAsync(typo, "identifier", new { userName = user.UserName });
        using var wrong = await SecondStepApp.PostSignInAsync(typo, "password", new { password = "wrong" });
        var failed = (await app.ReadAsync(user)).AccessFailedCount;

        var (browser, _) = await app.AfterPasswordAsync(user);
        var done = await SecondStepApp.SignInAsync(
            browser,
            Step,
            new { action = "passkey", credential = device.Get(await AskStepAsync(browser)) });

        Assert.Equal(1, failed);
        Assert.Equal("done", Text(done, "step"));
        Assert.Equal(0, (await app.ReadAsync(user)).AccessFailedCount);
    }

    [Fact]
    public async Task The_passkey_of_somebody_else_is_no_second_step()
    {
        await using var app = await StartAsync(PasskeyUse.SecondStep);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var otherAccount = await app.SignedInAsync(await app.AddUserAsync());
        using var device = new Authenticator();
        using var otherDevice = new Authenticator();
        _ = await AddAsync(account, device);
        _ = await AddAsync(otherAccount, otherDevice);

        var (browser, _) = await app.AfterPasswordAsync(user);

        await AssertStepRefusedAsync(browser, options => otherDevice.Get(options));
    }

    [Fact]
    public async Task After_a_reset_the_old_passkey_is_gone_and_a_new_one_can_be_set_up_at_the_sign_in()
    {
        const string setUp = "steps/set-up-two-factor";
        await using var app = await StartAsync(PasskeyUse.SecondStep);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var lost = new Authenticator();
        using var found = new Authenticator();
        _ = await AddAsync(account, lost);
        var (browser, _) = await app.AfterPasswordAsync(user);
        _ = await SecondStepApp.SignInAsync(browser, Step, new { action = "send-mail" });

        var next = await SecondStepApp.SignInAsync(
            browser,
            Step,
            new { action = "reset-code", code = app.Mails.LastCode() });
        var asked = await SecondStepApp.SignInAsync(browser, setUp, new { action = "ask-passkey" });
        var shown = await SecondStepApp.SignInAsync(
            browser,
            setUp,
            new
            {
                action = "passkey",
                credential = found.Create(Text(asked.GetProperty("data"), "passkeyOptions")!),
            });
        _ = await SecondStepApp.SignInAsync(browser, setUp, new { action = "continue" });

        Assert.True(next.GetProperty("data").GetProperty("canAddPasskey").GetBoolean());
        Assert.Equal(10, shown.GetProperty("data").GetProperty("recoveryCodes").GetArrayLength());
        var passkey = Assert.Single((await ListAsync(browser)).EnumerateArray());
        Assert.Equal(found.Id, Text(passkey, "passkeyId"));
    }

    [Fact]
    public async Task Adding_and_removing_needs_the_password_and_is_in_the_audit()
    {
        await using var app = await StartAsync(PasskeyUse.SecondStep);
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var device = new Authenticator();
        var wrong = new { currentPassword = "wrong" };

        using var notStarted = await account.SendJsonAsync(HttpMethod.Post, $"{Passkeys}/start", wrong);
        _ = await AddAsync(account, device);
        var isOn = (await app.ReadAsync(user)).TwoFactorEnabled;
        using var notRemoved = await account.SendJsonAsync(HttpMethod.Post, $"{Passkeys}/{device.Id}/remove", wrong);
        using var removed = await account.SendJsonAsync(
            HttpMethod.Post,
            $"{Passkeys}/{device.Id}/remove",
            RightPassword);
        using var again = await account.SendJsonAsync(
            HttpMethod.Post,
            $"{Passkeys}/{device.Id}/remove",
            RightPassword);

        await notStarted.AssertStatusAsync(HttpStatusCode.BadRequest);
        await notRemoved.AssertStatusAsync(HttpStatusCode.BadRequest);
        await removed.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.NotFound);
        Assert.True(isOn);
        Assert.False((await app.ReadAsync(user)).TwoFactorEnabled);
        Assert.Equal(0, (await ListAsync(account)).GetArrayLength());
        var records = await database.Database.ReadOutboxAsync(
            "identity",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(
            ["passkey-added", "two-factor-turned-on", "passkey-removed", "two-factor-turned-off"],
            key => Assert.Contains(
                records,
                record => record.Body.TryGetProperty("scopeKey", out var scope)
                    && scope.GetString() == $"audit.security.{key}"
                    && record.Body.GetProperty("entityId").GetString() == user.Id.ToString()));
    }

    [Fact]
    public async Task A_passkey_is_not_added_without_verifying_the_user_or_for_somebody_else()
    {
        await using var app = await StartAsync(PasskeyUse.SignIn);
        using var account = await app.SignedInAsync(await app.AddUserAsync());
        using var other = await app.SignedInAsync(await app.AddUserAsync());
        using var device = new Authenticator();
        var started = await SecondStepApp.PostAsync(account, $"{Passkeys}/start", RightPassword);
        var setUpToken = Text(started, "setUpToken");
        var options = Text(started, "options")!;

        using var notVerified = await account.SendJsonAsync(
            HttpMethod.Post,
            Passkeys,
            new { setUpToken, credential = device.Create(options, isUserVerified: false) });
        using var ofOther = await other.SendJsonAsync(
            HttpMethod.Post,
            Passkeys,
            new { setUpToken, credential = device.Create(options) });

        await notVerified.AssertProblemAsync(HttpStatusCode.BadRequest, "identity.passkey-not-added");
        await ofOther.AssertProblemAsync(HttpStatusCode.BadRequest, "identity.passkey-not-added");
    }

    [Fact]
    public async Task As_the_second_step_it_needs_the_ways_back_of_the_second_step()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => SecondStepApp.StartAsync(
            database.Database.ConnectionString,
            identity => identity.AddPasskeys(PasskeyUse.SecondStep)));

        Assert.Contains("AddTwoFactor", exception.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => new IdentityModuleBuilder().AddPasskeys(default));
    }

    private Task<SecondStepApp> StartAsync(PasskeyUse use) => SecondStepApp.StartAsync(
        database.Database.ConnectionString,
        identity => identity
            .AddTwoFactor("Test", ways => ways.UseRecoveryCodes().UseMailReset())
            .AddPasskeys(use));

    private static async Task<JsonElement> AddAsync(Browser account, Authenticator device)
    {
        var started = await SecondStepApp.PostAsync(account, $"{Passkeys}/start", RightPassword);
        var added = await SecondStepApp.PostAsync(account, Passkeys, new
        {
            setUpToken = Text(started, "setUpToken"),
            credential = device.Create(Text(started, "options")!),
            name = "Laptop",
        });
        return added.GetProperty("recoveryCodes");
    }

    private static async Task<JsonElement> ListAsync(Browser account)
    {
        using var response = await account.FetchAsync(Passkeys);
        return (await response.JsonAsync()).GetProperty("passkeys");
    }

    private static async Task<string> AskAsync(Browser browser) => Text(
        (await SecondStepApp.SignInAsync(browser, "passkey/options", new { returnUrl = "/orders" }))
            .GetProperty("data"),
        "options")!;

    private static async Task<string> AskStepAsync(Browser browser) => Text(
        (await SecondStepApp.SignInAsync(browser, Step, new { action = "ask-passkey" })).GetProperty("data"),
        "passkeyOptions")!;

    private static async Task AssertRefusedAsync(Browser browser, Func<string, string> answer)
    {
        using var refused = await SecondStepApp.PostSignInAsync(
            browser,
            "passkey",
            new { credential = answer(await AskAsync(browser)) });
        await refused.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.PasskeyRefused);
        Assert.Null(await browser.PermissionsAsync());
    }

    private static async Task AssertStepRefusedAsync(Browser browser, Func<string, string> answer)
    {
        using var refused = await SecondStepApp.PostSignInAsync(
            browser,
            Step,
            new { action = "passkey", credential = answer(await AskStepAsync(browser)) });
        await refused.AssertProblemAsync(HttpStatusCode.BadRequest, "identity.second-step-refused");
        Assert.Null(await browser.PermissionsAsync());
    }

    private static string? Text(JsonElement of, string property) => of.GetProperty(property).GetString();
}
