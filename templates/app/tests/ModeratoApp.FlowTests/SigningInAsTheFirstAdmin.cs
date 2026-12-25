using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.Migrations;
using Moderato.Testing.Integration;
using ModeratoApp.FlowTests.Fixtures;
//#if (tenantDb)
using ModeratoApp.Host.Seeding;
//#endif
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests;

[Trait("Category", "slow")]
public sealed class SigningInAsTheFirstAdmin(
    ModeratoAppApi api
) : IClassFixture<ModeratoAppApi>
{
    private const string Section = "Moderato:Identity:FirstAdmin";
    private const string Email = "first-admin@example.com";
    private const string OneTimePassword = "One-time-password-1";
    private const string OwnPassword = "Own-password-1";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_first_admin_may_do_everything_the_installation_offers()
    {
#pragma warning disable MOD0302 // The session and its cookies expire on the real clock: start there.
        api.Time.SetUtcNow(TimeProvider.System.GetUtcNow());
#pragma warning restore MOD0302
        await AddFirstAdminAsync();
        // The factory's test scheme is the default: a browser's request needs the session cookie read.
        await using var host = api.Factory.WithWebHostBuilder(web => web.ConfigureTestServices(
            services => services.PostConfigure<AuthenticationOptions>(
                options => options.DefaultAuthenticateScheme = BffDefaults.CookieScheme)));
        using var browser = host.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost/") });
        browser.DefaultRequestHeaders.Add("X-CSRF", "1");

        await PostAsync(browser, "identifier", new { userName = Email });
        await PostAsync(browser, "password", new { password = OneTimePassword });
        var done = await PostAsync(browser, "steps/change-password", new { newPassword = OwnPassword });

        Assert.Equal("done", done.GetProperty("step").GetString());
        var user = await browser.GetFromJsonAsync<JsonElement>("/bff/user", Cancellation);
        Assert.Equal(
            Offered().Order(StringComparer.Ordinal),
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()!).Order(
                StringComparer.Ordinal));
//#if (tenantDb)

        await DemoData.CreateTenantsAsync(host.Services, Cancellation);
        using var request = new HttpRequestMessage(
            new HttpMethod("QUERY"),
            $"/api/moderato/tenants/{DemoData.Tenants[0].Id}/users")
        {
            Content = JsonContent.Create(new { }),
        };
        using var users = await browser.SendAsync(request, Cancellation);
        await users.AssertStatusAsync(HttpStatusCode.OK);

        // The accounts of no organisation, such as this one.
        using var own = new HttpRequestMessage(new HttpMethod("QUERY"), "/api/moderato/identity/users")
        {
            Content = JsonContent.Create(new { }),
        };
        using var accounts = await browser.SendAsync(own, Cancellation);
        await accounts.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Contains(Email, await accounts.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
//#endif
    }

    private Task AddFirstAdminAsync() => ModeratoMigrator.MigrateAsync(
        new ConfigurationBuilder()
            .AddConfiguration(api.Services.GetRequiredService<IConfiguration>())
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ConfigurationPath.Combine(Section, "Email")] = Email,
                [ConfigurationPath.Combine(Section, "Password")] = OneTimePassword,
            })
            .Build(),
        DatabaseMigrations.Configure,
        Cancellation);

//#if (tenantDb)
    private IEnumerable<string> Offered() =>
        api.Services.GetRequiredService<IOptions<BffOptions>>().Value.RolePermissions["platform"];
//#else
    private IEnumerable<string> Offered() =>
        api.Services.GetRequiredService<IOptions<BffOptions>>().Value.RolePermissions.Values
            .SelectMany(permissions => permissions)
            .Distinct(StringComparer.Ordinal);
//#endif

    private static async Task<JsonElement> PostAsync(HttpClient browser, string step, object body)
    {
        using var response = await browser.PostAsJsonAsync($"/bff/sign-in/{step}", body, Cancellation);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }
}
