using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;

namespace Moderato.AspNetCore.Identity.Tests;

public sealed class RecordingSecurityEvents
{
    private readonly RecordedSecurityEvents _events = new();

    [Fact]
    public async Task A_sign_in_is_recorded_for_the_app_user_in_its_tenant()
    {
        await using var app = await StartAsync();

        using var browser = await app.PersonaBrowserAsync("teller");

        var user = await app.Users.FindByLoginAsync(
            IdentityDefaults.PersonaScheme,
            "teller",
            TestContext.Current.CancellationToken);
        var signedIn = Assert.Single(_events.All, e => e.Key == SecurityEventKeys.SignedIn);
        Assert.Equal(
            (user!.Id.ToString(), Guid.Parse(TestTenants.Acme)),
            (signedIn.AccountUserId, signedIn.TenantId));
    }

    [Fact]
    public async Task The_sign_in_of_a_disabled_user_is_recorded_as_failed()
    {
        await using var app = await StartAsync();
        var user = await SigningInWithOpenIdConnect.AddUserAsync(app, "d-1", roles: ["teller"]);
        await app.Users.UpdateAsync(user with { IsEnabled = false }, TestContext.Current.CancellationToken);
        using var browser = app.CreateBrowser();

        using var refused = await app.SignInAsync(browser, new FakeOidcUser("d-1", "Disabled"));

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var failed = Assert.Single(_events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, user.Id.ToString(), "disabled"),
            (failed.Key, failed.AccountUserId, failed.Parameters["reason"].Value));
    }

    [Fact]
    public async Task A_refused_unknown_login_is_recorded_without_who_it_was()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var refused = await app.SignInAsync(browser, new FakeOidcUser("stranger-1", "Sam Stranger"));

        var failed = Assert.Single(_events.All);
        Assert.Equal((SecurityEventKeys.SignInFailed, (string?)null), (failed.Key, failed.AccountUserId));
        Assert.Equal(["reason", "scheme"], failed.Parameters.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_refused_sign_in_is_recorded_in_the_requested_tenant_of_a_user_with_several()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        var user = new FakeOidcUser("stranger-1", "Sam Stranger")
        {
            Claims = new JsonObject { ["tenant_id"] = new JsonArray(TestTenants.Acme, TestTenants.Globex) },
        };

        using var refused = await app.SignInAsync(browser, user, TestTenants.Globex);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var failed = Assert.Single(_events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, Guid.Parse(TestTenants.Globex)),
            (failed.Key, failed.TenantId));
    }

    private Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        identity => identity.AddPersonaSignIn(),
        arrange: builder => builder.Services.AddSingleton<ISecurityEventRecorder>(_events));
}
