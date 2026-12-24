using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// The <c>persona</c> sign-in scheme of integration tests (ADR-0036): <c>personas.json</c>, test environments only.
/// </summary>
public sealed class SigningInAsAPersona
{
    [Fact]
    public async Task A_persona_signs_in_as_an_app_user_with_the_permissions_of_its_roles_and_its_tenant()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var browser = await app.PersonaBrowserAsync("teller");

        var user = await UserAsync(browser);

        var appUser = await app.Users.FindByLoginAsync(
            IdentityDefaults.PersonaScheme,
            "teller",
            TestContext.Current.CancellationToken);
        Assert.NotNull(appUser);
        Assert.Equal(appUser.Id.ToString(), user.GetProperty("sub").GetString());
        Assert.Equal("Tess Teller", user.GetProperty("name").GetString());
        Assert.Equal(TestTenants.Acme, user.GetProperty("tenantId").GetString());
        Assert.Equal(
            [IdentityApp.OpenAccounts, IdentityApp.ReadAccounts],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
        Assert.Equal(["teller"], appUser.Roles);
    }

    [Fact]
    public async Task The_same_persona_signs_in_as_the_same_app_user_again()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var first = await app.PersonaBrowserAsync("auditor");
        using var second = await app.PersonaBrowserAsync("auditor");

        Assert.Equal(
            (await UserAsync(first)).GetProperty("sub").GetString(),
            (await UserAsync(second)).GetProperty("sub").GetString());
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

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains(
            IdentityDefaults.PersonaScheme,
            json.RootElement.GetProperty("schemes").EnumerateArray().Select(
                scheme => scheme.GetProperty("name").GetString()));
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
        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        Assert.Equal("/bye", logout.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Unauthorized, user.StatusCode);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_host_refuses_to_start_with_personas_outside_the_allowed_environments(string environment)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => IdentityApp.StartAsync(i => i.AddPersonaSignIn(), environment: environment));

        Assert.Contains("Persona sign-in", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_host_refuses_to_start_with_personas_in_Production_even_when_the_configuration_allows_it()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => IdentityApp.StartAsync(
            i => i.AddPersonaSignIn(),
            new Dictionary<string, string?> { ["Moderato:Identity:Personas:Environments:0"] = "Production" },
            environment: "Production"));

        Assert.Contains("Production", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Concurrent_first_sign_ins_of_one_login_end_in_one_app_user()
    {
        using var lookups = new RacingLookups(2);
        await using var app = await IdentityApp.StartAsync(i =>
        {
            i.Services.AddSingleton<InMemoryAppUserStore>();
            i.Services.AddSingleton(lookups);
            i.UseAppUserStore<RacingAppUserStore>();
            i.AddPersonaSignIn();
        });

        var browsers = await Task.WhenAll(app.PersonaBrowserAsync("auditor"), app.PersonaBrowserAsync("auditor"));
        var subs = await Task.WhenAll(
            browsers.Select(async browser => (await UserAsync(browser)).GetProperty("sub").GetString()));
        foreach (var browser in browsers)
            browser.Dispose();

        Assert.Equal(subs[0], subs[1]);
        Assert.True(AppUserId.TryParse(subs[0], System.Globalization.CultureInfo.InvariantCulture, out var id));
        Assert.Single(await app.Users.GetLoginsAsync(id, TestContext.Current.CancellationToken));
        Assert.True(lookups.HasRaced);
    }

    [Fact]
    public async Task The_allowed_environments_are_configurable()
    {
        await using var app = await IdentityApp.StartAsync(
            i => i.AddPersonaSignIn(),
            new Dictionary<string, string?> { ["Moderato:Identity:Personas:Environments:0"] = "Demo" },
            environment: "Demo");

        Assert.Equal("Demo", app.Services.GetService(typeof(IHostEnvironment)) is IHostEnvironment host
            ? host.EnvironmentName
            : null);
    }

    internal static async Task<JsonElement> UserAsync(Browser browser)
    {
        using var response = await browser.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.Clone();
    }

    /// <summary>
    /// The first <c>count</c> login lookups wait for each other, so concurrent first sign-ins all see an unknown login.
    /// </summary>
    internal sealed class RacingLookups(
        int count
    ) : IDisposable
    {
        private readonly Barrier _barrier = new(count);
        private int _remaining = count;

        public bool HasRaced { get; private set; }

        public void Wait()
        {
            if (Interlocked.Decrement(ref _remaining) >= 0)
                HasRaced = _barrier.SignalAndWait(TimeSpan.FromSeconds(10));
        }

        public void Dispose() => _barrier.Dispose();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the DI container.")]
    private sealed class RacingAppUserStore(
        InMemoryAppUserStore inner,
        RacingLookups lookups
    ) : IAppUserStore
    {
        public ValueTask<AppUser?> FindByIdAsync(AppUserId id, CancellationToken ct) => inner.FindByIdAsync(id, ct);

        public async ValueTask<AppUser?> FindByLoginAsync(
            string loginProvider,
            string providerKey,
            CancellationToken ct)
        {
            var user = await inner.FindByLoginAsync(loginProvider, providerKey, ct);
            await Task.Run(lookups.Wait, ct);
            return user;
        }

        public ValueTask<bool> CreateAsync(AppUser user, UserLoginInfo login, CancellationToken ct) =>
            inner.CreateAsync(user, login, ct);

        public ValueTask UpdateAsync(AppUser user, CancellationToken ct) => inner.UpdateAsync(user, ct);

        public ValueTask SetRolesAsync(AppUserId user, IReadOnlyList<string> roles, CancellationToken ct) =>
            inner.SetRolesAsync(user, roles, ct);

        public ValueTask<bool> AddLoginAsync(AppUserId user, UserLoginInfo login, CancellationToken ct) =>
            inner.AddLoginAsync(user, login, ct);

        public ValueTask<IReadOnlyList<UserLoginInfo>> GetLoginsAsync(AppUserId user, CancellationToken ct) =>
            inner.GetLoginsAsync(user, ct);
    }
}
