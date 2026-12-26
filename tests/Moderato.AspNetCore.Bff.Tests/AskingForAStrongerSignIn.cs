using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>A role, a permission, a part of the app or an action can need more than being signed in.</summary>
public sealed class AskingForAStrongerSignIn
{
    private const string Accounts = "/accounts";
    private const string SecondStep = "second-step";

    [Fact]
    public async Task A_role_needs_a_second_step_and_another_role_does_not()
    {
        await using var app = await StartAsync(r => r.ForRole("teller", SignInRequirement.SecondStep));
        using var teller = await app.SignedInBrowserAsync(User("teller", "pwd"));
        using var auditor = await app.SignedInBrowserAsync(User("auditor", "pwd"));

        var asked = await ProblemAsync(teller, HttpMethod.Get, Accounts);

        Assert.Equal((BffProblemCodes.SecondStepRequired, SecondStep, null), asked);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(auditor, HttpMethod.Get, Accounts));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(teller, HttpMethod.Get, BffDefaults.UserPath));
    }

    [Fact]
    public async Task After_the_extra_step_the_user_goes_on()
    {
        await using var app = await StartAsync(r => r.ForRole("teller", SignInRequirement.SecondStep));
        using var browser = await app.SignedInBrowserAsync(User("teller", "pwd"));

        using var signIn = await app.SignInAsync(
            browser,
            User("teller", "pwd", "mfa"),
            BffDefaults.StepUpPath + SecondStep);
        using var page = await browser.NavigateAsync(signIn.Headers.Location!.OriginalString);

        Assert.Equal(BffDefaults.StepUpPath + SecondStep, signIn.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(browser, HttpMethod.Get, Accounts));
    }

    [Fact]
    public async Task A_provider_that_reports_nothing_does_not_meet_it_and_the_message_says_so()
    {
        await using var app = await StartAsync(r => r.ForRole("teller", SignInRequirement.SecondStep));
        using var browser = await app.SignedInBrowserAsync(User("teller"));

        using var response = await browser.FetchAsync(Accounts);

        var problem = await response.AssertProblemAsync(
            HttpStatusCode.Unauthorized,
            BffProblemCodes.SignInNotReported);
        Assert.Contains("your identity provider does not say", problem.Detail, StringComparison.Ordinal);
        Assert.Equal(
            BffProblemCodes.SignInNotReported,
            (await ProblemAsync(browser, HttpMethod.Delete, Accounts)).Code);
    }

    [Theory]
    [InlineData("gold", HttpStatusCode.OK)]
    [InlineData("silver", HttpStatusCode.Unauthorized)]
    public async Task The_app_says_which_acr_of_its_provider_is_a_second_step(string acr, HttpStatusCode expected)
    {
        await using var app = await StartAsync(
            r => r.ForRole("teller", SignInRequirement.SecondStep),
            new() { ["Moderato:Bff:SecondStepAcrValues:0"] = "gold" });
        using var browser = await app.SignedInBrowserAsync(
            User("teller") with { Claims = new JsonObject { ["acr"] = acr } });

        using var login = await LoginAsync(browser, SecondStep);

        Assert.Equal(expected, await StatusAsync(browser, HttpMethod.Get, Accounts));
        Assert.Equal("gold", QueryHelpers.ParseQuery(login.Headers.Location!.Query)["acr_values"]);
    }

    [Fact]
    public async Task A_permission_needs_it_only_when_it_is_used()
    {
        await using var app = await StartAsync(r => r.ForPermission(BffApp.OpenAccounts, SignInRequirement.SecondStep));
        using var teller = await app.SignedInBrowserAsync(User("teller", "pwd"));
        using var auditor = await app.SignedInBrowserAsync(User("auditor", "pwd"));

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(teller, HttpMethod.Get, Accounts));
        Assert.Equal(
            BffProblemCodes.SecondStepRequired,
            (await ProblemAsync(teller, HttpMethod.Post, Accounts)).Code);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(auditor, HttpMethod.Post, Accounts));
    }

    [Fact]
    public async Task A_part_of_the_app_needs_the_sign_in_of_the_staff()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(User("teller", "mfa"));

        var asked = await ProblemAsync(browser, HttpMethod.Get, "/platform/tenants");

        Assert.Equal((BffProblemCodes.OtherSignInRequired, "again", "staff"), asked);
    }

    [Fact]
    public async Task An_action_asks_to_sign_in_again_when_the_sign_in_at_the_provider_is_too_long_ago()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(SignedInAt(app.Time.GetUtcNow()));
        var before = await StatusAsync(browser, HttpMethod.Delete, Accounts);
        app.Time.Advance(TimeSpan.FromMinutes(6));

        var asked = await ProblemAsync(browser, HttpMethod.Delete, Accounts);
        using var login = await LoginAsync(browser, asked.StepUp!);
        // A new session, but the provider did not ask for the password again.
        using var silent = await app.SignInAsync(
            browser,
            SignedInAt(app.Time.GetUtcNow().AddHours(-1)),
            BffDefaults.StepUpPath + asked.StepUp);
        var afterSilent = await ProblemAsync(browser, HttpMethod.Delete, Accounts);
        using var again = await app.SignInAsync(
            browser,
            SignedInAt(app.Time.GetUtcNow()),
            BffDefaults.StepUpPath + asked.StepUp);

        Assert.Equal(HttpStatusCode.NoContent, before);
        Assert.Equal((BffProblemCodes.RecentSignInRequired, "300", null), asked);
        var query = QueryHelpers.ParseQuery(login.Headers.Location!.Query);
        Assert.Equal(("login", "300"), (query["prompt"].ToString(), query["max_age"].ToString()));
        Assert.Equal(BffProblemCodes.RecentSignInRequired, afterSilent.Code);
        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(browser, HttpMethod.Delete, Accounts));
    }

    [Fact]
    public async Task A_provider_that_says_when_only_if_asked_meets_it_after_the_extra_step()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(User("teller", "pwd"));

        var asked = await ProblemAsync(browser, HttpMethod.Delete, Accounts);
        using var again = await app.SignInAsync(
            browser,
            User("teller", "pwd"),
            BffDefaults.StepUpPath + asked.StepUp);

        Assert.Equal(BffProblemCodes.SignInNotReported, asked.Code);
        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(browser, HttpMethod.Delete, Accounts));
    }

    [Fact]
    public async Task All_requirements_must_be_met_and_one_extra_step_is_for_all()
    {
        await using var app = await StartAsync(r => r.ForRole("teller", SignInRequirement.SecondStep));
        using var browser = await app.SignedInBrowserAsync(SignedInAt(app.Time.GetUtcNow(), "mfa"));
        app.Time.Advance(TimeSpan.FromMinutes(6));

        var asked = await ProblemAsync(browser, HttpMethod.Delete, Accounts);

        Assert.Equal((BffProblemCodes.RecentSignInRequired, "second-step,300", null), asked);
    }

    [Fact]
    public async Task The_configuration_adds_roles_to_those_in_code()
    {
        await using var app = await StartAsync(
            r => r.ForRole("teller", SignInRequirement.SecondStep).LetTenantsRequireMore(),
            new() { ["Moderato:Bff:SignInRequirements:SecondStepRoles:0"] = "auditor" });
        using var teller = await app.SignedInBrowserAsync(User("teller", "pwd"));
        using var auditor = await app.SignedInBrowserAsync(User("auditor", "pwd"));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(teller, HttpMethod.Get, Accounts));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(auditor, HttpMethod.Get, Accounts));
    }

    // The tools of an AI client: the policy is asked without an endpoint.
    [Fact]
    public async Task An_access_token_never_gets_a_permission_that_needs_a_certain_sign_in()
    {
        await using var app = await StartAsync(r => r.ForPermission(BffApp.OpenAccounts, SignInRequirement.SecondStep));
        await using var scope = app.Services.CreateAsyncScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var token = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("permission", BffApp.OpenAccounts), new Claim("permission", BffApp.ReadAccounts)],
            "token"));

        Assert.False((await authorization.AuthorizeAsync(token, null, BffApp.OpenAccounts)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(token, null, BffApp.ReadAccounts)).Succeeded);
    }

    [Theory]
    [InlineData("/bff/signed-in", false, null)]
    [InlineData("/bff/signed-in?step-up=again", false, 0)]
    [InlineData("/bff/signed-in?step-up=second-step%2C300&to=%2Forders", true, 300)]
    [InlineData("/bff/signed-in?step-up=-1", false, 0)]
    public void The_return_address_says_what_the_extra_step_is_for(string target, bool hasSecondStep, int? seconds)
    {
        var stepUp = StepUp.Of(target);

        Assert.Equal(seconds is null, stepUp is null);
        Assert.Equal(hasSecondStep, stepUp?.HasSecondStep == true);
        Assert.Equal(seconds ?? 0, (int)(stepUp?.MaxAge ?? TimeSpan.Zero).TotalSeconds);
    }

    private static Task<BffApp> StartAsync(
        Action<SignInRequirementsBuilder>? requirements = null,
        Dictionary<string, string?>? settings = null) =>
        BffApp.StartAsync(
            settings,
            arrange: builder => builder.AddModeratoSignInRequirements(requirements ?? (_ => { })));

    private static FakeOidcUser User(string role, params string[] methods) => new($"u-{role}", role)
    {
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = [role],
        Claims = methods.Length == 0
            ? null
            : new JsonObject { ["amr"] = new JsonArray([.. methods.Select(method => (JsonNode)method)]) },
    };

    private static FakeOidcUser SignedInAt(DateTimeOffset time, string method = "pwd")
    {
        var user = User("teller", method);
        user.Claims!["auth_time"] = time.ToUnixTimeSeconds();
        return user;
    }

    private static Task<HttpResponseMessage> LoginAsync(Browser browser, string stepUp) =>
        browser.NavigateAsync($"/bff/login?returnUrl={Uri.EscapeDataString(BffDefaults.StepUpPath + stepUp)}");

    private static async Task<HttpStatusCode> StatusAsync(Browser browser, HttpMethod method, string path)
    {
        using var response = await browser.SendJsonAsync(method, path);
        return response.StatusCode;
    }

    private static async Task<(string? Code, string? StepUp, string? Scheme)> ProblemAsync(
        Browser browser,
        HttpMethod method,
        string path)
    {
        using var response = await browser.SendJsonAsync(method, path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.JsonAsync();
        var parameters = problem.GetProperty("parameters");
        return (
            problem.GetProperty("code").GetString(),
            parameters.GetProperty("stepUp").GetString(),
            parameters.TryGetProperty("scheme", out JsonElement scheme) ? scheme.GetString() : null);
    }
}
