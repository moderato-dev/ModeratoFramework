using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

// The mails and invitations have theirs in the tests of the account mails.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RefusingBreachedPasswords(
    AccountDatabase database
) : IClassFixture<AccountDatabase>
{
    private const string Breached = "P@ssw0rd";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Changing_the_own_password_to_a_breached_one_is_refused()
    {
        await using var app = await StartAsync();
        await app.AddLocalAccountAsync("own@contoso.test");
        using var browser = await app.SignInAsync("own@contoso.test");

        using var refused = await AccountApp.SendAsync(
            browser,
            HttpMethod.Post,
            "/password",
            new { currentPassword = AccountApp.Password, newPassword = Breached });

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains("PasswordBreached", await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replacing_a_one_time_password_by_a_breached_one_is_refused()
    {
        await using var app = await StartAsync();
        await app.AddLocalAccountAsync("once@contoso.test");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
            var user = (await users.FindByNameAsync("once@contoso.test"))!;
            user.HasOneTimePassword = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }

        using var browser = await app.SignInAsync("once@contoso.test");

        using var refused = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{BffDefaults.SignInStepsPath}/steps/change-password",
            new { newPassword = Breached });

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains("PasswordBreached", await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    private Task<AccountApp> StartAsync() => AccountApp.StartAsync(
        database.Database.ConnectionString,
        identity: identity => identity.RefuseBreachedPasswords(breached => breached.UseCommonPasswords()));
}
