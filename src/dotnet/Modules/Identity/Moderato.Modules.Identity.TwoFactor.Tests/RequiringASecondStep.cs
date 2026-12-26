using System.Net;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Identity.TwoFactor;

namespace Moderato.Modules.Identity.Tests;

// A role or an action needs a second step; who has none yet sets it up at the sign-in.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RequiringASecondStep(
    SecondStepDatabase database
) : IClassFixture<SecondStepDatabase>
{
    private const string SetUp = "steps/set-up-two-factor";

    [Fact]
    public async Task Who_has_none_yet_sets_it_up_first_and_then_goes_on_to_where_they_were()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync("admin");

        var (browser, asked) = await app.AfterPasswordAsync(user);
        var before = await browser.PermissionsAsync();
        var question = await SecondStepApp.SignInAsync(browser, SetUp, new { action = "ask-authenticator" });
        var key = AuthenticatorApp.KeyOf(question.GetProperty("data").GetProperty("key").GetString()!);
        _ = await SecondStepApp.SignInAsync(browser, SetUp, new { action = "authenticator", code = app.CodeNow(key) });
        var done = await SecondStepApp.SignInAsync(browser, SetUp, new { action = "done" });

        Assert.Equal("set-up-two-factor", asked.StepName());
        Assert.Null(before);
        Assert.Equal("/orders", done.GetProperty("url").GetString());
        Assert.Equal(HttpStatusCode.OK, await UsersAsync(browser));
        browser.Dispose();
    }

    [Fact]
    public async Task Another_role_signs_in_without_one()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync("reader");

        using var browser = await app.SignedInAsync(user);

        Assert.Equal(HttpStatusCode.OK, await UsersAsync(browser));
    }

    [Fact]
    public async Task Who_has_one_answers_it_and_goes_on()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync("reader");
        using var account = await app.SignedInAsync(user);
        var (key, _) = await app.SetUpAuthenticatorAsync(account);

        var browser = app.Visitor();
        var returnUrl = BffDefaults.StepUpPath + "second-step";
        _ = await SecondStepApp.SignInAsync(browser, "identifier", new { userName = user.UserName, returnUrl });
        var asked = await SecondStepApp.SignInAsync(browser, "password", new { password = SecondStepApp.Password });
        var done = await SecondStepApp.SignInAsync(
            browser,
            "steps/two-factor",
            new { action = "authenticator", code = app.CodeNow(key) });

        Assert.Equal("two-factor", asked.StepName());
        Assert.Equal(returnUrl, done.GetProperty("url").GetString());
        browser.Dispose();
    }

    [Fact]
    public async Task For_an_action_who_has_none_yet_sets_it_up_too()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync("reader");
        using var browser = app.Visitor();

        var returnUrl = BffDefaults.StepUpPath + "second-step";
        _ = await SecondStepApp.SignInAsync(browser, "identifier", new { userName = user.UserName, returnUrl });
        var asked = await SecondStepApp.SignInAsync(browser, "password", new { password = SecondStepApp.Password });

        Assert.Equal("set-up-two-factor", asked.StepName());
    }

    private Task<SecondStepApp> StartAsync() => SecondStepApp.StartAsync(
        database.Database.ConnectionString,
        identity => identity.AddTwoFactor("Test", ways => ways.UseRecoveryCodes()),
        requirements => requirements.ForRole("admin", SignInRequirement.SecondStep));

    private static async Task<HttpStatusCode> UsersAsync(Browser browser)
    {
        using var response = await browser.SendJsonAsync(new HttpMethod("QUERY"), SecondStepApp.Users, new { });
        return response.StatusCode;
    }
}
