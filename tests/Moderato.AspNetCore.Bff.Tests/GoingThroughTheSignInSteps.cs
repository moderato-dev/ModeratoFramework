using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>The steps between the password and the session (ADR-0069): the server decides the next one, and nobody is
/// signed in before the last.</summary>
public sealed class GoingThroughTheSignInSteps
{
    private const string UserName = "alice@contoso.test";
    private const string OneTimePassword = "One-time-secret-1";
    private const string OwnPassword = "Own-secret-2";
    private const string Steps = BffDefaults.SignInStepsPath;

    [Fact]
    public async Task With_a_one_time_password_the_user_chooses_an_own_one_before_there_is_a_session()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        var afterPassword = await PostedStateAsync(await SignInAsync(browser, OneTimePassword));
        var hadSession = HasSession(browser);
        var afterChange = await PostedStateAsync(await ChangePasswordAsync(browser, OwnPassword));

        Assert.Equal("change-password", afterPassword.GetProperty("step").GetString());
        Assert.Equal(6, afterPassword.GetProperty("data").GetProperty("minLength").GetInt32());
        Assert.False(hadSession);
        Assert.Equal(
            ("done", "/accounts"),
            (afterChange.GetProperty("step").GetString(), afterChange.GetProperty("url").GetString()));
        Assert.True(HasSession(browser));
    }

    [Fact]
    public async Task The_next_sign_in_takes_only_the_own_password_and_asks_nothing_more()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var first = await SignInAsync(browser, OneTimePassword);
        using var changed = await ChangePasswordAsync(browser, OwnPassword);
        using var other = app.CreateBrowser();

        using var old = await SignInAsync(other, OneTimePassword);
        var own = await PostedStateAsync(await SignInAsync(other, OwnPassword));

        await old.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.CredentialsRefused);
        Assert.Equal("done", own.GetProperty("step").GetString());
    }

    [Theory]
    [InlineData("short", "PasswordTooShort")]
    [InlineData("", "PasswordTooShort")]
    [InlineData(OneTimePassword, "PasswordUnchanged")]
    public async Task A_new_password_that_breaks_a_rule_keeps_the_user_on_the_step(string password, string reason)
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, OneTimePassword);

        using var refused = await ChangePasswordAsync(browser, password);

        await refused.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.PasswordRefused);
        Assert.Contains(
            reason,
            (await refused.JsonAsync()).GetProperty("reasons").EnumerateArray().Select(
                item => item.GetProperty("code").GetString()));
        Assert.Equal("change-password", await StepAsync(browser));
        Assert.True((await AliceAsync(app)).HasOneTimePassword);
        Assert.False(HasSession(browser));
    }

    [Fact]
    public async Task A_step_cannot_be_skipped_by_calling_the_next_address_directly()
    {
        await using var app = await StartAsync(builder => builder.Services.AddScoped<ISignInStep, TermsStep>());
        using var browser = app.CreateBrowser();

        using var withoutStart = await PostAsync(browser, "steps/terms", new { });
        using var identified = await PostAsync(browser, "identifier", new { userName = UserName });
        using var beforePassword = await PostAsync(browser, "steps/terms", new { });
        using var password = await PostAsync(browser, "password", new { password = OneTimePassword });
        using var beforeChange = await PostAsync(browser, "steps/terms", new { });
        using var passwordAgain = await PostAsync(browser, "password", new { password = OneTimePassword });
        using var unknown = await PostAsync(browser, "steps/done", new { });
        using var user = await browser.FetchAsync(BffDefaults.UserPath);
        using var accounts = await browser.FetchAsync("/accounts");

        foreach (var skipped in new[] { withoutStart, beforePassword, beforeChange, passwordAgain, unknown })
            await skipped.AssertProblemAsync(HttpStatusCode.Conflict, BffProblemCodes.SignInStepMismatch);
        Assert.Equal(HttpStatusCode.Unauthorized, user.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, accounts.StatusCode);
        Assert.Equal("change-password", await StepAsync(browser));
        Assert.False(HasSession(browser));
    }

    [Fact]
    public async Task Every_step_comes_once_in_the_order_of_the_framework()
    {
        await using var app = await StartAsync(builder => builder.Services.AddScoped<ISignInStep, TermsStep>());
        using var browser = app.CreateBrowser();

        var first = await PostedStateAsync(await SignInAsync(browser, OneTimePassword));
        var second = await PostedStateAsync(await ChangePasswordAsync(browser, OwnPassword));
        var hadSession = HasSession(browser);
        var last = await PostedStateAsync(await PostAsync(browser, "steps/terms", new { }));

        Assert.Equal(
            ["change-password", "terms", "done"],
            new[] { first, second, last }.Select(state => state.GetProperty("step").GetString()));
        Assert.False(hadSession);
    }

    [Fact]
    public async Task Reloading_the_page_stays_on_the_step_and_starting_again_forgets_it()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, OneTimePassword);

        var reloaded = await StepAsync(browser);
        using var restarted = await PostAsync(browser, "restart", new { });

        Assert.Equal("change-password", reloaded);
        Assert.Equal("identifier", (await restarted.JsonAsync()).GetProperty("step").GetString());
        Assert.Equal("identifier", await StepAsync(browser));
    }

    [Fact]
    public async Task A_sign_in_left_halfway_is_over_after_fifteen_minutes()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, OneTimePassword);
        app.Time.Advance(TimeSpan.FromMinutes(15));

        using var late = await ChangePasswordAsync(browser, OwnPassword);

        await late.AssertProblemAsync(HttpStatusCode.Conflict, BffProblemCodes.SignInStepMismatch);
        Assert.Equal("identifier", await StepAsync(browser));
    }

    [Fact]
    public async Task A_password_reset_by_someone_else_in_the_meantime_ends_the_sign_in()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, OneTimePassword);
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        await users.UpdateSecurityStampAsync(await AliceAsync(app));

        using var refused = await ChangePasswordAsync(browser, OwnPassword);

        await refused.AssertProblemAsync(HttpStatusCode.Conflict, BffProblemCodes.SignInStepMismatch);
        Assert.Equal("identifier", await StepAsync(browser));
    }

    [Fact]
    public async Task The_cookie_of_the_flow_holds_only_an_id_and_an_old_one_is_worth_nothing()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var identified = await PostAsync(browser, "identifier", new { userName = UserName });
        var early = FlowCookie(browser);
        using var password = await PostAsync(browser, "password", new { password = OneTimePassword });
        var late = FlowCookie(browser);
        browser.SetCookie(early);

        var step = await StepAsync(browser);

        Assert.True(late.IsStrict);
        Assert.Equal(43, late.Value.Length);
        Assert.NotEqual(early.Value, late.Value);
        Assert.Equal("identifier", step);
    }

    [Fact]
    public async Task Choosing_a_password_is_a_security_event()
    {
        var events = new RecordedSecurityEvents();
        await using var app = await StartAsync(
            builder => builder.Services.AddSingleton<ISecurityEventRecorder>(events));
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, OneTimePassword);

        using var changed = await ChangePasswordAsync(browser, OwnPassword);

        Assert.Equal(
            [SecurityEventKeys.PasswordChanged, SecurityEventKeys.SignedIn],
            events.All.Select(recorded => recorded.Key));
        Assert.Equal((await AliceAsync(app)).Id, events.All[0].AccountUserId);
    }

    private static async Task<BffApp> StartAsync(Action<WebApplicationBuilder>? arrange = null)
    {
        var app = await BffApp.StartAsync(arrange: builder =>
        {
            builder.Services.AddSingleton<IUserStore<TestAccount>, InMemoryUserStore>();
            builder.Services.AddIdentityCore<TestAccount>().AddSignInManager().AddDefaultTokenProviders();
            builder.AddModeratoBffLocalSignIn<TestAccount>();
            arrange?.Invoke(builder);
        });
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        var result = await users.CreateAsync(
            new TestAccount { UserName = UserName, HasOneTimePassword = true },
            OneTimePassword);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Code)));
        return app;
    }

    private static async Task<TestAccount> AliceAsync(BffApp app) =>
        (await app.Services.GetRequiredService<UserManager<TestAccount>>().FindByNameAsync(UserName))!;

    private static bool HasSession(Browser browser) => browser.Cookies.Any(cookie => cookie.Name == "__Host-bff");

    private static BrowserCookie FlowCookie(Browser browser) =>
        Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff-sign-in");

    private static async Task<string?> StepAsync(Browser browser) =>
        (await browser.SignInStateAsync()).GetProperty("step").GetString();

    private static Task<HttpResponseMessage> PostAsync(Browser browser, string path, object body) =>
        browser.SendJsonAsync(HttpMethod.Post, $"{Steps}/{path}", body);

    private static Task<HttpResponseMessage> ChangePasswordAsync(Browser browser, string newPassword) =>
        PostAsync(browser, "steps/change-password", new { newPassword });

    private static async Task<HttpResponseMessage> SignInAsync(Browser browser, string password)
    {
        using var identified = await PostAsync(
            browser,
            "identifier",
            new { userName = UserName, returnUrl = "/accounts" });
        return await PostAsync(browser, "password", new { password });
    }

    private static async Task<JsonElement> PostedStateAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.JsonAsync();
        }
    }

    // As a feature package adds one, in the place of consent.
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by dependency injection.")]
    private sealed class TermsStep : ISignInStep
    {
        public SignInStepOrder Order => (SignInStepOrder)400;

        public string Name => "terms";

        public Task<bool> IsNeededAsync(SignInFlow flow, CancellationToken ct) => Task.FromResult(true);

        public Task<object?> DescribeAsync(SignInFlow flow, CancellationToken ct) =>
            Task.FromResult<object?>(null);

        public Task<SignInStepResult> CompleteAsync(
            HttpContext context,
            SignInFlow flow,
            JsonElement input,
            CancellationToken ct) => Task.FromResult(new SignInStepResult(flow));
    }
}
