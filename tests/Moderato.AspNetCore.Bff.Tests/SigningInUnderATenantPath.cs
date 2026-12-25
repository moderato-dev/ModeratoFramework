using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.MultiTenancy;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>With the tenant in the path every page stays under it, while the identity provider knows one redirect URI
/// for all tenants.</summary>
public sealed class SigningInUnderATenantPath
{
    private static readonly FakeOidcUser Eva = new("eva", "Eva")
    {
        TenantId = Guid.Parse(TestTenants.Acme),
        Roles = ["auditor"],
    };

    [Fact]
    public async Task The_identity_provider_returns_to_the_one_registered_url_and_the_browser_to_the_tenant()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/t/acme/bff/login?returnUrl=/t/acme/orders");
        using var callback = await app.SignInAsync(browser, Eva, "/t/acme/orders", at: "/t/acme");

        Assert.Equal("https://app.test/bff/signin-oidc", QueryOf(login, "redirect_uri"));
        Assert.Equal("/t/acme/orders", callback.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("", "/")]
    [InlineData("/t/acme", "/")]
    [InlineData("/t/acme", "/t/acme/")]
    public async Task Without_a_page_to_return_to_the_user_lands_on_the_tenants_start_page(string at, string page)
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Eva, page, at: at);

        Assert.Equal("/t/acme/", callback.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Signing_out_uses_the_one_registered_url_and_ends_on_the_tenants_start_page()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, Eva, at: "/t/acme");
        using var user = await browser.FetchAsync("/t/acme/bff/user");
        using var json = JsonDocument.Parse(
            await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var logoutUrl = json.RootElement.GetProperty("logoutUrl").GetString()!;

        using var logout = await browser.NavigateAsync(logoutUrl);
        using var signedOut = await browser.NavigateAsync(
            app.IdentityProvider.EndSession(logout.Headers.Location!).ToString());

        Assert.StartsWith("/t/acme/bff/logout", logoutUrl, StringComparison.Ordinal);
        Assert.Equal("https://app.test/bff/signout-callback-oidc", QueryOf(logout, "post_logout_redirect_uri"));
        Assert.Equal("/t/acme/", signedOut.Headers.Location!.ToString());
    }

    [Fact]
    public async Task A_user_of_another_tenant_sees_that_tenants_no_access_page()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var callback = await app.SignInAsync(browser, Eva, at: "/t/globex");
        using var page = await browser.NavigateAsync(callback.Headers.Location!.ToString());

        Assert.Equal("/t/globex/bff/tenant-no-access", callback.Headers.Location!.ToString());
        Assert.Contains(
            "href=\"/t/globex/bff/login\"",
            await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_sign_in_page_sends_a_signed_in_user_on_to_the_tenants_page()
    {
        await using var app = await BffApp.StartAsync(
            arrange: builder =>
            {
                builder.Services.AddSingleton<IUserStore<TestAccount>, InMemoryUserStore>();
                builder.Services.AddIdentityCore<TestAccount>().AddSignInManager();
                builder.AddModeratoBffLocalSignIn<TestAccount>();
            },
            tenants: tenants => tenants.UsePath("/t/{tenant}"));
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, Eva, at: "/t/acme");

        var state = await browser.SignInStateAsync("?returnUrl=/orders", at: "/t/acme");
        using var next = await browser.NavigateAsync(state.GetProperty("continueAs").GetProperty("url").GetString()!);

        Assert.Equal("Eva", state.GetProperty("continueAs").GetProperty("name").GetString());
        Assert.Equal("/t/acme/orders", next.Headers.Location!.ToString());
    }

    [Fact]
    public async Task A_login_that_names_two_tenants_is_refused()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync($"/t/acme/bff/login?tenant={TestTenants.Globex}");

        await login.AssertProblemAsync(HttpStatusCode.BadRequest, TenancyProblemCodes.TenantConflict);
    }

    [Fact]
    public async Task A_path_wins_from_the_session_choice_without_changing_it()
    {
        await using var app = await BffApp.StartAsync(
            tenants: tenants => tenants.UsePath("/t/{tenant}").UseSessionChoice());
        using var browser = app.CreateBrowser();
        using var callback = await app.SignInAsync(browser, Eva, at: "/t/acme");

        using var chosen = await browser.FetchAsync("/accounts");
        using var other = await browser.FetchAsync("/t/globex/accounts");

        Assert.Equal(HttpStatusCode.OK, chosen.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
    }

    private static Task<BffApp> StartAsync() => BffApp.StartAsync(tenants: tenants => tenants.UsePath("/t/{tenant}"));

    private static string? QueryOf(HttpResponseMessage redirect, string name) =>
        QueryHelpers.ParseQuery(redirect.Headers.Location!.Query)[name];
}
