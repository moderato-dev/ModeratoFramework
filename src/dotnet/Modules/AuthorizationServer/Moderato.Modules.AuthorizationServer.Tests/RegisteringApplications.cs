using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RegisteringApplications(
    ConnectAppFixture fixture
) : IClassFixture<ConnectAppFixture>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private string OwnName => fixture.App.App.Services.GetRequiredService<IHostEnvironment>().ApplicationName;

    [Fact]
    public async Task Registering_again_changes_the_application()
    {
        var app = fixture.App;
        var first = ConnectApp.Desktop with { ClientId = "changing", Kind = ApplicationKind.McpClient };
        await app.RegisterAsync(first);

        await app.RegisterAsync(first with { DisplayName = "Changed", PermissionGroups = [ConnectApp.Read] });

        var changed = Assert.Single(
            await app.Applications.ListAsync(Cancel),
            application => application.ClientId == "changing");
        Assert.Equal(
            (ApplicationKind.McpClient, "Changed", true),
            (changed.Kind, changed.DisplayName, changed.IsTrusted));
        Assert.Equal([ConnectApp.Read], changed.PermissionGroups);
        Assert.Equal(first.RedirectUris, changed.RedirectUris);
    }

    [Fact]
    public async Task Several_instances_register_the_same_application_at_once()
    {
        var app = fixture.App;

        await Task.WhenAll(Enumerable.Range(0, 4).Select(
            _ => app.RegisterAsync(ConnectApp.Desktop with { ClientId = "at-once" })));

        Assert.Single(
            await app.Applications.ListAsync(Cancel),
            application => application.ClientId == "at-once");
    }

    [Fact]
    public async Task Removing_an_application_ends_its_connections()
    {
        var app = fixture.App;
        await app.RegisterAsync(ConnectApp.Desktop with { ClientId = "leaving" });
        var tokens = await app.ConnectAsync("iris", clientId: "leaving");
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));

        Assert.True(await app.Applications.RemoveAsync("leaving", Cancel));

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        Assert.False(await app.Applications.RemoveAsync("leaving", Cancel));
    }

    [Fact]
    public async Task An_application_that_is_not_trusted_does_not_connect_without_asking_the_user()
    {
        var app = fixture.App;
        await app.RegisterAsync(ConnectApp.Desktop with { ClientId = "unknown", IsTrusted = false });
        using var browser = await app.SignInAsync("jana");

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("client_id", "unknown")));

        Assert.Equal(Errors.ConsentRequired, ConnectApp.AnswerIn(response)["error"]);
    }

    [Fact]
    public async Task The_app_itself_is_a_web_application_that_gets_no_tokens()
    {
        var app = fixture.App;
        await app.RegisterAsync(new ApplicationRegistration(OwnName, ApplicationKind.WebApplication));
        using var browser = await app.SignInAsync("kim");

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("client_id", OwnName)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            await app.Applications.ListAsync(Cancel),
            application => application.ClientId == OwnName && application.Kind == ApplicationKind.WebApplication);
    }

    [Fact]
    public async Task Another_program_cannot_take_the_name_of_the_app() => await AssertRefusedAsync(
        ConnectApp.Desktop with { ClientId = OwnName.ToUpperInvariant(), Kind = ApplicationKind.WebApplication });

    [Fact]
    public async Task A_registration_that_is_not_valid_is_refused()
    {
        await AssertRefusedAsync(ConnectApp.Desktop with { PermissionGroups = ["everything"] });
        await AssertRefusedAsync(ConnectApp.Desktop with { RedirectUris = [] });
        await AssertRefusedAsync(ConnectApp.Desktop with { Kind = (ApplicationKind)9 });
        await AssertRefusedAsync(ConnectApp.Desktop with { ClientId = new string('a', 101) });
    }

    private async Task AssertRefusedAsync(ApplicationRegistration application) =>
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.App.RegisterAsync(application));
}
