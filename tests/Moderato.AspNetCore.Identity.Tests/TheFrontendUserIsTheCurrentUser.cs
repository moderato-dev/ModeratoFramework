using System.Net;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// The contract the shell relies on (#107): <c>useAuth().user.id</c> (<c>sub</c> of <c>/bff/user</c>) is the backend's
/// <see cref="Context.ICurrentUser.UserId"/>, and both are the app user id, whatever the sign-in scheme.
/// </summary>
public sealed class TheFrontendUserIsTheCurrentUser
{
    [Fact]
    public async Task After_an_OpenID_Connect_sign_in_the_current_user_is_the_app_user_not_the_provider_subject()
    {
        await using var app = await IdentityApp.StartAsync(settings: IdentityApp.OpenSignIn);
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("idp-subject-1", "Jan Janssens")
            {
                Tenant = "acme",
                TenantId = Guid.Parse(TestTenants.Acme),
            });

        var sub = (await SigningInAsAPersona.UserAsync(browser)).GetProperty("sub").GetString();

        var appUser = await app.Users.FindByLoginAsync(
            IdentityApp.OidcLoginProvider(app),
            "idp-subject-1",
            TestContext.Current.CancellationToken);
        Assert.Equal(appUser!.Id.ToString(), sub);
        Assert.NotEqual("idp-subject-1", sub);
        Assert.Equal(sub, await CurrentUserAsync(browser));
    }

    [Fact]
    public async Task After_a_persona_sign_in_the_sub_is_the_current_user()
    {
        await using var app = await IdentityApp.StartAsync(i => i.AddPersonaSignIn());
        using var browser = await app.PersonaBrowserAsync("teller");

        var sub = (await SigningInAsAPersona.UserAsync(browser)).GetProperty("sub").GetString();

        Assert.Equal(sub, await CurrentUserAsync(browser));
    }

    private static async Task<string?> CurrentUserAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdentityApp.MeResponse>(
            TestContext.Current.CancellationToken))!.UserId;
    }
}
