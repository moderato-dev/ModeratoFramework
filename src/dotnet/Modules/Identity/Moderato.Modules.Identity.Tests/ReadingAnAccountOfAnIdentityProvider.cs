using System.Net;
using Microsoft.AspNetCore.Builder;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity.Tests;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingAnAccountOfAnIdentityProvider(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private static readonly FakeOidcUser Ada = new("provider-ada", "Ada")
    {
        Email = "ada@contoso.test",
        IsEmailVerified = true,
        Tenant = "acme",
        TenantId = Guid.Parse(TestTenants.Acme),
    };

    [Fact]
    public async Task What_the_provider_sends_is_read_only_and_follows_every_sign_in()
    {
        await using var app = await StartAsync();
        using var first = await app.SignedInBrowserAsync(Ada);

        using var renamed = await AccountApp.SaveAsync(first, 0, "Somebody");
        using var again = await app.SignedInBrowserAsync(Ada with { Name = "Ada Lovelace" });

        await renamed.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        var account = await AccountApp.AccountOfAsync(again);
        Assert.Equal(
            ("Ada Lovelace", true, "ada@contoso.test", true),
            (account.Name, account.IsNameReadOnly, account.Email, account.IsEmailVerified));
        Assert.Equal(BffDefaults.OpenIdConnectScheme, Assert.Single(account.Logins).Scheme);
    }

    [Fact]
    public async Task The_time_zone_is_still_the_choice_of_the_user()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(
            Ada with { Id = "provider-language", Email = "language@contoso.test" });

        using var saved = await AccountApp.SaveAsync(browser, 0, Ada.Name, timeZone: "Europe/Brussels");

        await saved.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("Europe/Brussels", (await AccountApp.AccountOfAsync(browser)).TimeZone);
    }

    [Fact]
    public async Task There_is_no_password_to_change()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignedInBrowserAsync(
            Ada with { Id = "provider-password", Email = "password@contoso.test" });

        using var refused = await AccountApp.SendAsync(
            browser,
            HttpMethod.Post,
            "/password",
            new { currentPassword = "a", newPassword = "b" });

        await refused.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        Assert.Null((await AccountApp.AccountOfAsync(browser)).Password);
    }

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        settings: IdentityApp.OpenSignIn,
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.Services.AddModeratoETags();
            builder.AddIdentityModule(identity => identity
                .UseSqlServer(database.Database.ConnectionString)
                .UseUsersPerTenant()
                .AddAccountPage());
        },
        map: web => web.MapGroup("").RequireBffCsrfHeader().MapModules());
}
