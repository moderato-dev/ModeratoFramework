using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>The <c>persona</c> sign-in scheme of integration tests (ADR-0036): <c>personas.json</c>, test environments only.</summary>
public sealed class SigningInAsAPersona
{
    [Fact]
    public async Task A_persona_signs_in_as_an_app_user_with_the_permissions_of_its_roles_and_its_tenant()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var browser = await app.PersonaBrowserAsync("teller");

        var user = await UserAsync(browser);

        var appUser = await app.Users.FindByLoginAsync(IdentityDefaults.PersonaScheme, "teller", TestContext.Current.CancellationToken);
        Assert.NotNull(appUser);
        Assert.Equal(appUser.Id.ToString(), user.GetProperty("sub").GetString());
        Assert.Equal("Tess Teller", user.GetProperty("name").GetString());
        Assert.Equal("acme", user.GetProperty("tenantId").GetString());
        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
        Assert.Equal(["teller"], appUser.Roles);
    }

    [Fact]
    public async Task The_same_persona_signs_in_as_the_same_app_user_again()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var first = await app.PersonaBrowserAsync("auditor");
        using var second = await app.PersonaBrowserAsync("auditor");

        Assert.Equal((await UserAsync(first)).GetProperty("sub").GetString(), (await UserAsync(second)).GetProperty("sub").GetString());
    }

    [Fact]
    public async Task An_unknown_persona_is_rejected()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync("/bff/login?scheme=persona&persona=nobody");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdentityProblemCodes.UnknownPersona);
    }

    [Fact]
    public async Task The_persona_scheme_is_listed_as_a_sign_in_scheme()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync(BffDefaults.SchemesPath);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains(IdentityDefaults.PersonaScheme, json.RootElement.GetProperty("schemes").EnumerateArray().Select(scheme => scheme.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Without_the_persona_scheme_there_is_no_persona_sign_in()
    {
        await using var app = await IdentityApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync("/bff/login?scheme=persona&persona=teller");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.UnknownSignInScheme);
    }

    [Fact]
    public async Task Logout_of_a_persona_ends_only_the_session()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var browser = await app.PersonaBrowserAsync("teller");
        var logoutUrl = (await UserAsync(browser)).GetProperty("logoutUrl").GetString();

        using var logout = await browser.NavigateAsync(logoutUrl + "&returnUrl=%2Fbye");

        Assert.Equal("/bye", logout.Headers.Location!.OriginalString);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_host_refuses_to_start_with_personas_outside_the_allowed_environments(string environment)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => IdentityApp.StartAsync(i => i.AddPersonaSignIn(), environment: environment));

        Assert.Contains("Personas", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_allowed_environments_are_configurable()
    {
        await using var app = await IdentityApp.StartAsync(
            i => i.AddPersonaSignIn(),
            new Dictionary<string, string?> { ["Moderato:Identity:Personas:Environments:0"] = "Demo" },
            environment: "Demo");

        Assert.Equal("Demo", app.Services.GetService(typeof(IHostEnvironment)) is IHostEnvironment host ? host.EnvironmentName : null);
    }

    internal static async Task<JsonElement> UserAsync(Browser browser)
    {
        using var response = await browser.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.Clone();
    }
}
