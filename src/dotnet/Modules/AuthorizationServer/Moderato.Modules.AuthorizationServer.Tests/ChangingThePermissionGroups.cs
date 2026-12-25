using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

// Each test starts the app twice on one database: before and after a release with other permission groups.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingThePermissionGroups(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>,
    IDisposable
{
    private const string Later = "later";
    private const string Everything = $"offline_access {ConnectApp.Read} {ConnectApp.Open} {Later}";

    private readonly ProductDocuments _documents = new();
    private readonly InMemoryAppUserStore _users = new();
    private readonly X509Certificate2 _certificate = TestCertificates.Create(validUntilYear: 2040);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_known_client_can_ask_for_a_new_group_at_once(bool hasDocument)
    {
        var client = await ConnectBeforeAsync(hasDocument, hasLaterGroup: false);

        await using var app = await StartAsync(hasLaterGroup: true);
        using var browser = await app.SignInAsync("ada");
        using var response = await NavigateAsync(browser, client.Id, Everything);

        Assert.True(ConnectApp.IsAskingTheUser(response), $"{response.Headers.Location}");
        Assert.Equal(
            [(ConnectApp.Read, false), (ConnectApp.Open, false), (Later, true)],
            (await ConnectApp.QuestionInAsync(browser, response)).GetProperty("data")
                .GetProperty("groups").EnumerateArray().Select(IsNewIn));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_new_group_is_not_given_to_a_connection_that_exists(bool hasDocument)
    {
        var client = await ConnectBeforeAsync(hasDocument, hasLaterGroup: false);

        await using var app = await StartAsync(hasLaterGroup: true);

        Assert.Equal([ConnectApp.Open, ConnectApp.Read], await ScopesAfterRefreshAsync(app, client));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_group_the_app_no_longer_has_ends_and_cannot_be_asked_for(bool hasDocument)
    {
        var client = await ConnectBeforeAsync(hasDocument, hasLaterGroup: true);

        await using var app = await StartAsync(hasLaterGroup: false);

        Assert.Equal([ConnectApp.Open, ConnectApp.Read], await ScopesAfterRefreshAsync(app, client));
        using var browser = await app.SignInAsync("ada");
        using var gone = await NavigateAsync(browser, client.Id, Everything);
        Assert.Equal(Errors.InvalidScope, ConnectApp.AnswerIn(gone)["error"]);
        using var left = await NavigateAsync(
            browser,
            client.Id,
            $"offline_access {ConnectApp.Read} {ConnectApp.Open}");
        Assert.True(ConnectApp.IsAskingTheUser(left), $"{left.Headers.Location}");
    }

    [Fact]
    public async Task A_client_with_a_stored_copy_of_the_groups_can_ask_for_a_new_one()
    {
        var client = await ConnectBeforeAsync(hasDocument: false, hasLaterGroup: false);
        await using var app = await StartAsync(hasLaterGroup: true);
        await StoreGroupsAsync(app, client.Id, ConnectApp.Read);

        using var browser = await app.SignInAsync("ada");
        using var response = await NavigateAsync(browser, client.Id, Everything);

        Assert.True(ConnectApp.IsAskingTheUser(response), $"{response.Headers.Location}");
    }

    public void Dispose()
    {
        _documents.Dispose();
        _certificate.Dispose();
    }

    private Task<ConnectApp> StartAsync(bool hasLaterGroup) => ConnectApp.StartAsync(
        database,
        users: _users,
        server: server =>
        {
            server.UseCertificates(_ => TestCertificates.Both(_certificate));
            if (hasLaterGroup)
                server.AddPermissionGroup(Later, IdentityApp.ReadAccounts);
        },
        services: _documents.AddTo);

    // The client connects with every group the app has then.
    private async Task<(string Id, Tokens Tokens)> ConnectBeforeAsync(bool hasDocument, bool hasLaterGroup)
    {
        await using var app = await StartAsync(hasLaterGroup);
        await app.Applications.RemoveAsync(KnownMcpClients.ClaudeCode, Cancel);
        var clientId = hasDocument
            ? KnownMcpClients.ClaudeCode
            : (await app.App.Services.GetRequiredService<SelfRegisteredClients>().RegisterAsync(
                new ClientMetadata(null, [new Uri(ConnectApp.RedirectUri)]),
                Cancel)).ClientId;
        var scope = hasLaterGroup ? Everything : $"offline_access {ConnectApp.Read} {ConnectApp.Open}";
        return (clientId, await app.ConnectAsync("ada", clientId: clientId, scope: scope));
    }

    private static Task<HttpResponseMessage> NavigateAsync(Browser browser, string clientId, string scope) =>
        browser.NavigateAsync(ConnectApp.AuthorizeUrl(("client_id", clientId), ("scope", scope)));

    private static (string Name, bool IsNew) IsNewIn(JsonElement group) =>
        (group.GetProperty("name").GetString()!, group.GetProperty("isNew").GetBoolean());

    private static async Task<IEnumerable<string>> ScopesAfterRefreshAsync(
        ConnectApp app,
        (string Id, Tokens Tokens) client)
    {
        using var refreshed = await app.RefreshAsync(client.Tokens, client.Id);
        var body = await refreshed.Content.ReadAsStringAsync(Cancel);
        Assert.True(refreshed.IsSuccessStatusCode, body);
        return JsonElement.Parse(body).GetProperty("scope").GetString()!.Split(' ')
            .Where(scope => scope != Scopes.OfflineAccess)
            .Order();
    }

    // As older versions stored it: with the groups of the moment it registered.
    private static async Task StoreGroupsAsync(ConnectApp app, string clientId, params string[] groups)
    {
        await using var scope = app.App.Services.CreateAsyncScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var stored = (await applications.FindByClientIdAsync(clientId, Cancel))!;
        var descriptor = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(descriptor, stored, Cancel);
        descriptor.Permissions.UnionWith(groups.Select(group => Permissions.Prefixes.Scope + group));
        await applications.UpdateAsync(stored, descriptor, Cancel);
    }
}
